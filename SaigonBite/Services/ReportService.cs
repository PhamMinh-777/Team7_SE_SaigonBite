using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using SaigonBite.Data;

namespace SaigonBite.Services;

public class HubReportRow
{
    public int HubId { get; set; }
    public string Name { get; set; } = "";
    public int OrderCount { get; set; }
    public decimal AvgPrepMinutes { get; set; }
    public decimal LoadPercent { get; set; }
    public int QuietKitchenDiscountCount { get; set; }
}

public class ReportService(SaigonBiteDbContext db)
{
    public Task<List<HubReportRow>> GenerateReportR2(DateOnly from, DateOnly to)
    {
        if (from > to || to == DateOnly.MaxValue) throw new ValidationException("Choose a valid reporting period.");
        return db.Database.SqlQuery<HubReportRow>($"EXEC dbo.usp_Report_HubUtilization {from}, {to}").ToListAsync();
    }
}
