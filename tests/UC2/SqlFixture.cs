using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SaigonBite.Data;
using Xunit;

namespace UC2.Tests;

public class SqlFixture : IAsyncLifetime
{
    private readonly SqlConnectionStringBuilder connection = new(Environment.GetEnvironmentVariable("SAIGONBITE_TEST_CONNECTION")
        ?? @"Server=.\MSSQLSERVER02;Integrated Security=true;TrustServerCertificate=true;Encrypt=false;Connect Timeout=5");
    private readonly string database = "SaigonBiteTest_" + Guid.NewGuid().ToString("N");
    private bool created;
    public int Customer { get; private set; }

    public SaigonBiteDbContext Open() => new(new DbContextOptionsBuilder<SaigonBiteDbContext>()
        .UseSqlServer(connection.ConnectionString).Options);

    public async Task InitializeAsync()
    {
        connection.InitialCatalog = "master";
        using (var master = Open()) await master.Database.ExecuteSqlRawAsync($"CREATE DATABASE [{database}]");
        created = true;
        connection.InitialCatalog = database;
        using var db = Open();
        var schema = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "schema.sql"));
        var parts = Regex.Split(schema, @"(?im)^USE SaigonBiteDB;\s*\r?\nGO[ \t]*\r?$");
        Assert.Equal(2, parts.Length);
        await db.Database.OpenConnectionAsync();
        await RunBatches(db, parts[1]);
        await RunBatches(db, await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "migration.sql")));
        await db.Database.ExecuteSqlRawAsync("INSERT dbo.Users(LoginName,PasswordHash,PasswordSalt,DisplayName,UserRole) VALUES('test',0x01,0x02,'Test','LOCAL')");
        Customer = await db.Users.Select(u => u.UserId).SingleAsync();
    }

    private static async Task RunBatches(SaigonBiteDbContext db, string script)
    {
        foreach (var batch in Regex.Split(script, @"(?im)^GO[ \t]*\r?$").Where(b => !string.IsNullOrWhiteSpace(b)))
            await db.Database.ExecuteSqlRawAsync(batch);
    }

    public async Task DisposeAsync()
    {
        if (!created) return;
        connection.InitialCatalog = "master";
        SqlConnection.ClearAllPools();
        using var master = Open();
        await master.Database.ExecuteSqlRawAsync($"DROP DATABASE [{database}]");
    }
}
