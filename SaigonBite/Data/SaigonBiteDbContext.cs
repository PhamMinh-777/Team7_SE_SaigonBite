using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;
using SaigonBite.Models.Entities;

namespace SaigonBite.Data;

public partial class SaigonBiteDbContext : DbContext
{
    public SaigonBiteDbContext()
    {
    }

    public SaigonBiteDbContext(DbContextOptions<SaigonBiteDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<Brand> Brands { get; set; }

    public virtual DbSet<CashCollectionRecord> CashCollectionRecords { get; set; }

    public virtual DbSet<Category> Categories { get; set; }

    public virtual DbSet<DeliveryFeeBand> DeliveryFeeBands { get; set; }

    public virtual DbSet<DeliveryNote> DeliveryNotes { get; set; }

    public virtual DbSet<Hub> Hubs { get; set; }

    public virtual DbSet<HubBrand> HubBrands { get; set; }

    public virtual DbSet<KitchenStaffProfile> KitchenStaffProfiles { get; set; }

    public virtual DbSet<LocalCustomerProfile> LocalCustomerProfiles { get; set; }

    public virtual DbSet<MenuItem> MenuItems { get; set; }

    public virtual DbSet<Order> Orders { get; set; }

    public virtual DbSet<OrderLine> OrderLines { get; set; }

    public virtual DbSet<OrderStatus> OrderStatuses { get; set; }

    public virtual DbSet<OrderStatusHistory> OrderStatusHistories { get; set; }

    public virtual DbSet<OrderTransition> OrderTransitions { get; set; }

    public virtual DbSet<Payment> Payments { get; set; }

    public virtual DbSet<PaymentMethod> PaymentMethods { get; set; }

    public virtual DbSet<PricingConfig> PricingConfigs { get; set; }

    public virtual DbSet<RushHourWindow> RushHourWindows { get; set; }

    public virtual DbSet<ShipperProfile> ShipperProfiles { get; set; }

    public virtual DbSet<TouristProfile> TouristProfiles { get; set; }

    public virtual DbSet<User> Users { get; set; }

    public virtual DbSet<Voucher> Vouchers { get; set; }

    public virtual DbSet<VwHubLoad> VwHubLoads { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        if (!optionsBuilder.IsConfigured)
            optionsBuilder.UseSqlServer("Name=ConnectionStrings:DefaultConnection");
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Brand>(entity =>
        {
            entity.Property(e => e.UpdatedAt).HasPrecision(0).HasDefaultValueSql("sysutcdatetime()");
            entity.Property(e => e.IsAvailable).HasDefaultValue(true);
            entity.HasKey(e => e.BrandId).HasName("PK__Brands__DAD4F05E2B6520BE");

            entity.ToTable(tb => tb.HasTrigger("tr_Brands_NoDelete"));

            entity.HasIndex(e => e.Name, "UQ_Brands_Name").IsUnique();

            entity.Property(e => e.CreatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.Description).HasMaxLength(500);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.LogoUrl).HasMaxLength(300);
            entity.Property(e => e.Name).HasMaxLength(100);
        });

        modelBuilder.Entity<CashCollectionRecord>(entity =>
        {
            entity.HasKey(e => e.CollectionId).HasName("PK__CashColl__7DE6BC04011A25F2");

            entity.HasIndex(e => e.OrderId, "UQ__CashColl__C3905BCE86D40FA1").IsUnique();

            entity.Property(e => e.Amount).HasColumnType("decimal(12, 0)");
            entity.Property(e => e.CollectedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");

            entity.HasOne(d => d.Order).WithOne(p => p.CashCollectionRecord)
                .HasForeignKey<CashCollectionRecord>(d => d.OrderId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__CashColle__Order__4E53A1AA");

            entity.HasOne(d => d.Shipper).WithMany(p => p.CashCollectionRecords)
                .HasForeignKey(d => d.ShipperId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__CashColle__Shipp__4F47C5E3");
        });

        modelBuilder.Entity<Category>(entity =>
        {
            entity.HasKey(e => e.CategoryId).HasName("PK__Categori__19093A0BE33682E8");

            entity.ToTable(tb => tb.HasTrigger("tr_Categories_NoDelete"));

            entity.HasIndex(e => e.Name, "UQ_Categories_Name").IsUnique();

            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.Name).HasMaxLength(80);
        });

        modelBuilder.Entity<DeliveryFeeBand>(entity =>
        {
            entity.HasKey(e => e.BandId).HasName("PK__Delivery__A03693A88E47EC6B");

            entity.Property(e => e.Fee).HasColumnType("decimal(12, 0)");
            entity.Property(e => e.MaxKm).HasColumnType("decimal(5, 2)");
            entity.Property(e => e.MinKm).HasColumnType("decimal(5, 2)");
        });

        modelBuilder.Entity<DeliveryNote>(entity =>
        {
            entity.HasKey(e => e.NoteId).HasName("PK__Delivery__EACE355F1C3B9040");

            entity.ToTable(tb => tb.HasTrigger("tr_DeliveryNotes_Protect"));

            entity.HasIndex(e => new { e.OrderId, e.ShipperId }, "IX_DeliveryNotes_Order");

            entity.Property(e => e.Content).HasMaxLength(1000);
            entity.Property(e => e.CreatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.NoteStatus)
                .HasMaxLength(10)
                .IsUnicode(false)
                .HasDefaultValue("DRAFT");
            entity.Property(e => e.UpdatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");

            entity.HasOne(d => d.Order).WithMany(p => p.DeliveryNotes)
                .HasForeignKey(d => d.OrderId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__DeliveryN__Order__45BE5BA9");

            entity.HasOne(d => d.Shipper).WithMany(p => p.DeliveryNotes)
                .HasForeignKey(d => d.ShipperId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__DeliveryN__Shipp__46B27FE2");
        });

        modelBuilder.Entity<Hub>(entity =>
        {
            entity.HasKey(e => e.HubId).HasName("PK__Hubs__9F4FFEEF16E0DCF5");

            entity.ToTable(tb => tb.HasTrigger("tr_Hubs_NoDelete"));

            entity.HasIndex(e => e.Name, "UQ_Hubs_Name").IsUnique();

            entity.Property(e => e.Address).HasMaxLength(250);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.Latitude).HasColumnType("decimal(9, 6)");
            entity.Property(e => e.Longitude).HasColumnType("decimal(9, 6)");
            entity.Property(e => e.Name).HasMaxLength(100);
        });

        modelBuilder.Entity<HubBrand>(entity =>
        {
            entity.HasKey(e => new { e.HubId, e.BrandId });

            entity.Property(e => e.AssignedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.IsActive).HasDefaultValue(true);

            entity.HasOne(d => d.Brand).WithMany(p => p.HubBrands)
                .HasForeignKey(d => d.BrandId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__HubBrands__Brand__03F0984C");

            entity.HasOne(d => d.Hub).WithMany(p => p.HubBrands)
                .HasForeignKey(d => d.HubId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__HubBrands__HubId__02FC7413");
        });

        modelBuilder.Entity<KitchenStaffProfile>(entity =>
        {
            entity.HasKey(e => e.UserId).HasName("PK__KitchenS__1788CC4C2D7398C5");

            entity.ToTable(tb => tb.HasTrigger("tr_KitchenStaffProfiles_Role"));

            entity.Property(e => e.UserId).ValueGeneratedNever();
            entity.Property(e => e.Phone).HasMaxLength(15).IsUnicode(false);

            entity.HasOne(d => d.Hub).WithMany(p => p.KitchenStaffProfiles)
                .HasForeignKey(d => d.HubId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_KitchenStaff_Hub");

            entity.HasOne(d => d.User).WithOne(p => p.KitchenStaffProfile)
                .HasForeignKey<KitchenStaffProfile>(d => d.UserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__KitchenSt__UserI__74AE54BC");
        });

        modelBuilder.Entity<LocalCustomerProfile>(entity =>
        {
            entity.HasKey(e => e.UserId).HasName("PK__LocalCus__1788CC4C3ABA3490");

            entity.ToTable(tb => tb.HasTrigger("tr_LocalCustomerProfiles_Role"));

            entity.HasIndex(e => e.Phone, "UQ_LocalPhone").IsUnique();

            entity.Property(e => e.UserId).ValueGeneratedNever();
            entity.Property(e => e.DefaultAddress).HasMaxLength(250);
            entity.Property(e => e.Phone)
                .HasMaxLength(15)
                .IsUnicode(false);

            entity.HasOne(d => d.User).WithOne(p => p.LocalCustomerProfile)
                .HasForeignKey<LocalCustomerProfile>(d => d.UserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__LocalCust__UserI__66603565");
        });

        modelBuilder.Entity<MenuItem>(entity =>
        {
            entity.Property(e => e.CreatedAt).HasPrecision(0).HasDefaultValueSql("sysutcdatetime()");
            entity.HasKey(e => e.MenuItemId).HasName("PK__MenuItem__8943F722965186F7");

            entity.ToTable(tb => tb.HasTrigger("tr_MenuItems_NoDelete"));

            entity.HasIndex(e => new { e.BrandId, e.IsActive, e.IsAvailable }, "IX_MenuItems_Brand");

            entity.HasIndex(e => new { e.BrandId, e.Name }, "UQ_MenuItem_Brand_Name").IsUnique();

            entity.Property(e => e.Description).HasMaxLength(500);
            entity.Property(e => e.ImageUrl).HasMaxLength(300);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.IsAvailable).HasDefaultValue(true);
            entity.Property(e => e.Name).HasMaxLength(150);
            entity.Property(e => e.Price).HasColumnType("decimal(12, 0)");
            entity.Property(e => e.UpdatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");

            entity.HasOne(d => d.Brand).WithMany(p => p.MenuItems)
                .HasForeignKey(d => d.BrandId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__MenuItems__Brand__0D7A0286");

            entity.HasOne(d => d.Category).WithMany(p => p.MenuItems)
                .HasForeignKey(d => d.CategoryId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__MenuItems__Categ__0E6E26BF");
        });

        modelBuilder.Entity<Order>(entity =>
        {
            entity.HasKey(e => e.OrderId).HasName("PK__Orders__C3905BCF06A41EFF");

            entity.ToTable(tb => tb.HasTrigger("tr_Orders_NoDelete"));

            entity.HasIndex(e => e.CreatedAt, "IX_Orders_CreatedAt");

            entity.HasIndex(e => new { e.CustomerId, e.CreatedAt }, "IX_Orders_Customer").IsDescending(false, true);

            entity.HasIndex(e => new { e.HubId, e.Status }, "IX_Orders_Hub_Status");

            entity.HasIndex(e => new { e.ShipperId, e.Status }, "IX_Orders_Shipper").HasFilter("([ShipperId] IS NOT NULL)");

            entity.Property(e => e.BaseDeliveryFeeSnapshot).HasColumnType("decimal(12, 0)");
            entity.Property(e => e.CodLimitSnapshot).HasColumnType("decimal(14, 4)");
            entity.Property(e => e.CreatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.DeliveryAddress).HasMaxLength(250);
            entity.Property(e => e.DeliveryFee).HasColumnType("decimal(12, 0)");
            entity.Property(e => e.DistanceKm).HasColumnType("decimal(5, 2)");
            entity.Property(e => e.FreeDeliveryThresholdSnapshot).HasColumnType("decimal(14, 4)");
            entity.Property(e => e.HubLoadAtOrder).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.MinSubtotalSnapshot).HasColumnType("decimal(14, 4)");
            entity.Property(e => e.OrderCode)
                .HasMaxLength(16)
                .IsUnicode(false)
                .HasComputedColumnSql("(concat('KSB-',[OrderId]))", true);
            entity.Property(e => e.PaymentMethod)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.QuietDiscount).HasColumnType("decimal(12, 0)");
            entity.Property(e => e.QuietRate).HasColumnType("decimal(5, 4)");
            entity.Property(e => e.RainSurcharge).HasColumnType("decimal(12, 0)");
            entity.Property(e => e.RawTotal).HasColumnType("decimal(14, 2)");
            entity.Property(e => e.RoundedTotal).HasColumnType("decimal(12, 0)");
            entity.Property(e => e.RowVer)
                .IsRowVersion()
                .IsConcurrencyToken();
            entity.Property(e => e.RushSurcharge).HasColumnType("decimal(12, 0)");
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .IsUnicode(false)
                .HasDefaultValue("PLACED");
            entity.Property(e => e.SubtotalAmount).HasColumnType("decimal(12, 0)");
            entity.Property(e => e.UpdatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.VoucherDiscount).HasColumnType("decimal(12, 0)");
            entity.Property(e => e.VoucherMaxDiscountSnapshot).HasColumnType("decimal(12, 0)");
            entity.Property(e => e.VoucherMinSubtotalSnapshot).HasColumnType("decimal(12, 0)");
            entity.Property(e => e.VoucherTypeSnapshot)
                .HasMaxLength(10)
                .IsUnicode(false);
            entity.Property(e => e.VoucherValueSnapshot).HasColumnType("decimal(12, 2)");

            entity.HasOne(d => d.Customer).WithMany(p => p.OrderCustomers)
                .HasForeignKey(d => d.CustomerId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Orders__Customer__1EA48E88");

            entity.HasOne(d => d.Hub).WithMany(p => p.Orders)
                .HasForeignKey(d => d.HubId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Orders__HubId__1F98B2C1");

            entity.HasOne(d => d.PaymentMethodNavigation).WithMany(p => p.Orders)
                .HasForeignKey(d => d.PaymentMethod)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Orders__PaymentM__2CF2ADDF");

            entity.HasOne(d => d.Shipper).WithMany(p => p.OrderShippers)
                .HasForeignKey(d => d.ShipperId)
                .HasConstraintName("FK__Orders__ShipperI__208CD6FA");

            entity.HasOne(d => d.StatusNavigation).WithMany(p => p.Orders)
                .HasForeignKey(d => d.Status)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Orders__Status__22751F6C");

            entity.HasOne(d => d.Voucher).WithMany(p => p.Orders)
                .HasForeignKey(d => d.VoucherId)
                .HasConstraintName("FK__Orders__VoucherI__2A164134");
        });

        modelBuilder.Entity<OrderLine>(entity =>
        {
            entity.HasKey(e => e.OrderLineId).HasName("PK__OrderLin__29068A1034BC4D69");

            entity.HasIndex(e => e.OrderId, "IX_OrderLines_Order");

            entity.HasIndex(e => new { e.OrderId, e.MenuItemId }, "UQ_OrderLine").IsUnique();

            entity.Property(e => e.BrandName).HasMaxLength(100);
            entity.Property(e => e.CategoryName).HasMaxLength(80);
            entity.Property(e => e.ItemName).HasMaxLength(150);
            entity.Property(e => e.LineTotal)
                .HasComputedColumnSql("([UnitPrice]*[Quantity])", true)
                .HasColumnType("decimal(23, 0)");
            entity.Property(e => e.UnitPrice).HasColumnType("decimal(12, 0)");

            entity.HasOne(d => d.MenuItem).WithMany(p => p.OrderLines)
                .HasForeignKey(d => d.MenuItemId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__OrderLine__MenuI__339FAB6E");

            entity.HasOne(d => d.Order).WithMany(p => p.OrderLines)
                .HasForeignKey(d => d.OrderId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__OrderLine__Order__32AB8735");
        });

        modelBuilder.Entity<OrderStatus>(entity =>
        {
            entity.HasKey(e => e.StatusCode).HasName("PK__OrderSta__6A7B44FD64FA1800");

            entity.Property(e => e.StatusCode)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.Description).HasMaxLength(100);
        });

        modelBuilder.Entity<OrderStatusHistory>(entity =>
        {
            entity.HasKey(e => e.HistoryId).HasName("PK__OrderSta__4D7B4ABDBE4A02B4");

            entity.ToTable("OrderStatusHistory", tb =>
                {
                    tb.HasTrigger("tr_OrderStatusHistory_NoDelete");
                    tb.HasTrigger("tr_OrderStatusHistory_NoUpdate");
                });

            entity.HasIndex(e => new { e.OrderId, e.ChangedAt }, "IX_History_Order");

            entity.Property(e => e.ChangedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.FromStatus)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.Reason).HasMaxLength(300);
            entity.Property(e => e.ToStatus)
                .HasMaxLength(20)
                .IsUnicode(false);

            entity.HasOne(d => d.ChangedByNavigation).WithMany(p => p.OrderStatusHistories)
                .HasForeignKey(d => d.ChangedBy)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__OrderStat__Chang__41EDCAC5");

            entity.HasOne(d => d.FromStatusNavigation).WithMany(p => p.OrderStatusHistoryFromStatusNavigations)
                .HasForeignKey(d => d.FromStatus)
                .HasConstraintName("FK__OrderStat__FromS__40058253");

            entity.HasOne(d => d.Order).WithMany(p => p.OrderStatusHistories)
                .HasForeignKey(d => d.OrderId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__OrderStat__Order__3F115E1A");

            entity.HasOne(d => d.ToStatusNavigation).WithMany(p => p.OrderStatusHistoryToStatusNavigations)
                .HasForeignKey(d => d.ToStatus)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__OrderStat__ToSta__40F9A68C");
        });

        modelBuilder.Entity<OrderTransition>(entity =>
        {
            entity.HasKey(e => new { e.FromStatus, e.ToStatus, e.ActorRole });

            entity.Property(e => e.FromStatus)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.ToStatus)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.ActorRole)
                .HasMaxLength(10)
                .IsUnicode(false);

            entity.HasOne(d => d.FromStatusNavigation).WithMany(p => p.OrderTransitionFromStatusNavigations)
                .HasForeignKey(d => d.FromStatus)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__OrderTran__FromS__4D94879B");

            entity.HasOne(d => d.ToStatusNavigation).WithMany(p => p.OrderTransitionToStatusNavigations)
                .HasForeignKey(d => d.ToStatus)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__OrderTran__ToSta__4E88ABD4");
        });

        modelBuilder.Entity<Payment>(entity =>
        {
            entity.HasKey(e => e.PaymentId).HasName("PK__Payments__9B556A385630B118");

            entity.HasIndex(e => e.OrderId, "UQ__Payments__C3905BCE96EDF6CB").IsUnique();

            entity.Property(e => e.Amount).HasColumnType("decimal(12, 0)");
            entity.Property(e => e.GatewayRef)
                .HasMaxLength(100)
                .IsUnicode(false);
            entity.Property(e => e.Method)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.PaidAt).HasPrecision(0);
            entity.Property(e => e.RefundedAt).HasPrecision(0);
            entity.Property(e => e.Status)
                .HasMaxLength(15)
                .IsUnicode(false);

            entity.HasOne(d => d.MethodNavigation).WithMany(p => p.Payments)
                .HasForeignKey(d => d.Method)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Payments__Method__3A4CA8FD");

            entity.HasOne(d => d.Order).WithOne(p => p.Payment)
                .HasForeignKey<Payment>(d => d.OrderId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Payments__OrderI__395884C4");
        });

        modelBuilder.Entity<PaymentMethod>(entity =>
        {
            entity.HasKey(e => e.MethodCode).HasName("PK__PaymentM__11E9210C6244A930");

            entity.Property(e => e.MethodCode)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.DisplayName).HasMaxLength(50);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
        });

        modelBuilder.Entity<PricingConfig>(entity =>
        {
            entity.HasKey(e => e.ConfigKey).HasName("PK__PricingC__4A30678529B4AE70");

            entity.ToTable("PricingConfig");

            entity.Property(e => e.ConfigKey)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.ConfigValue).HasColumnType("decimal(14, 4)");
            entity.Property(e => e.Note).HasMaxLength(200);
        });

        modelBuilder.Entity<RushHourWindow>(entity =>
        {
            entity.HasKey(e => e.WindowId).HasName("PK__RushHour__1EEC6429B93D03AC");

            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.Surcharge).HasColumnType("decimal(12, 0)");
        });

        modelBuilder.Entity<ShipperProfile>(entity =>
        {
            entity.HasKey(e => e.UserId).HasName("PK__ShipperP__1788CC4C7C71F14B");

            entity.ToTable(tb => tb.HasTrigger("tr_ShipperProfiles_Role"));

            entity.Property(e => e.UserId).ValueGeneratedNever();
            entity.Property(e => e.IsAvailable).HasDefaultValue(true);
            entity.Property(e => e.Phone)
                .HasMaxLength(15)
                .IsUnicode(false);

            entity.HasOne(d => d.User).WithOne(p => p.ShipperProfile)
                .HasForeignKey<ShipperProfile>(d => d.UserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__ShipperPr__UserI__70DDC3D8");
        });

        modelBuilder.Entity<TouristProfile>(entity =>
        {
            entity.HasKey(e => e.UserId).HasName("PK__TouristP__1788CC4CB6A9352A");

            entity.ToTable(tb => tb.HasTrigger("tr_TouristProfiles_Role"));

            entity.HasIndex(e => e.PassportNo, "UQ_TouristPassport").IsUnique();

            entity.Property(e => e.UserId).ValueGeneratedNever();
            entity.Property(e => e.DefaultAddress).HasMaxLength(250);
            entity.Property(e => e.Email).HasMaxLength(150);
            entity.Property(e => e.Nationality).HasMaxLength(60);
            entity.Property(e => e.PassportNo)
                .HasMaxLength(20)
                .IsUnicode(false);

            entity.HasOne(d => d.User).WithOne(p => p.TouristProfile)
                .HasForeignKey<TouristProfile>(d => d.UserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__TouristPr__UserI__6C190EBB");
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(e => e.UserId).HasName("PK__Users__1788CC4C163402A5");

            entity.ToTable(tb =>
                {
                    tb.HasTrigger("tr_Users_NoDelete");
                    tb.HasTrigger("tr_Users_RoleImmutable");
                });

            entity.HasIndex(e => e.LoginName, "UQ_Users_LoginName").IsUnique();

            entity.Property(e => e.CreatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.DisplayName).HasMaxLength(100);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.LoginName).HasMaxLength(100);
            entity.Property(e => e.PasswordHash).HasMaxLength(256);
            entity.Property(e => e.PasswordSalt).HasMaxLength(64);
            entity.Property(e => e.UserRole)
                .HasMaxLength(10)
                .IsUnicode(false);
        });

        modelBuilder.Entity<Voucher>(entity =>
        {
            entity.HasKey(e => e.VoucherId).HasName("PK__Vouchers__3AEE7921BA78994E");

            entity.ToTable(tb => tb.HasTrigger("tr_Vouchers_NoDelete"));

            entity.HasIndex(e => e.Code, "UQ_Vouchers_Code").IsUnique();

            entity.Property(e => e.Code)
                .HasMaxLength(30)
                .IsUnicode(false);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.MaxDiscount).HasColumnType("decimal(12, 0)");
            entity.Property(e => e.MinSubtotal).HasColumnType("decimal(12, 0)");
            entity.Property(e => e.ValidFrom).HasPrecision(0);
            entity.Property(e => e.ValidTo).HasPrecision(0);
            entity.Property(e => e.Value).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.VoucherType)
                .HasMaxLength(10)
                .IsUnicode(false);
        });

        modelBuilder.Entity<VwHubLoad>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("vw_HubLoad");

            entity.Property(e => e.HubId).ValueGeneratedOnAdd();
            entity.Property(e => e.LoadBand)
                .HasMaxLength(10)
                .IsUnicode(false);
            entity.Property(e => e.LoadPercent).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.Name).HasMaxLength(100);
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
