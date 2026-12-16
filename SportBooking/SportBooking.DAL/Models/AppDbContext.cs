using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;

namespace SportBooking.Models;

public partial class AppDbContext : DbContext
{
    public AppDbContext()
    {
    }

    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<AuditLog> AuditLogs { get; set; }

    public virtual DbSet<Booking> Bookings { get; set; }

    public virtual DbSet<BookingPriceDetail> BookingPriceDetails { get; set; }

    public virtual DbSet<BookingService> BookingServices { get; set; }

    public virtual DbSet<BookingStatusHistory> BookingStatusHistories { get; set; }

    public virtual DbSet<Complaint> Complaints { get; set; }

    public virtual DbSet<Court> Courts { get; set; }

    public virtual DbSet<CourtImage> CourtImages { get; set; }

    public virtual DbSet<CourtMaintenanceSchedule> CourtMaintenanceSchedules { get; set; }

    public virtual DbSet<CourtPricingRule> CourtPricingRules { get; set; }

    public virtual DbSet<Facility> Facilities { get; set; }

    public virtual DbSet<FacilityPolicy> FacilityPolicies { get; set; }

    public virtual DbSet<FacilityStaff> FacilityStaffs { get; set; }

    public virtual DbSet<OwnerApplication> OwnerApplications { get; set; }

    public virtual DbSet<Payment> Payments { get; set; }

    public virtual DbSet<Role> Roles { get; set; }

    public virtual DbSet<Service> Services { get; set; }

    public virtual DbSet<SportCategory> SportCategories { get; set; }

    public virtual DbSet<User> Users { get; set; }

    public virtual DbSet<UserRole> UserRoles { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.HasKey(e => e.AuditLogId).HasName("PK__AuditLog__EB5F6CBD3E7FCAD4");

            entity.HasIndex(e => new { e.FacilityId, e.CreatedAt }, "IX_AuditLogs_Facility");

            entity.Property(e => e.Action)
                .HasMaxLength(100)
                .IsUnicode(false);
            entity.Property(e => e.CreatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.EntityId)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.EntityName)
                .HasMaxLength(100)
                .IsUnicode(false);

            entity.HasOne(d => d.Facility).WithMany(p => p.AuditLogs)
                .HasForeignKey(d => d.FacilityId)
                .HasConstraintName("FK__AuditLogs__Facil__756D6ECB");

            entity.HasOne(d => d.User).WithMany(p => p.AuditLogs)
                .HasForeignKey(d => d.UserId)
                .HasConstraintName("FK__AuditLogs__UserI__74794A92");
        });

        modelBuilder.Entity<Booking>(entity =>
        {
            entity.HasKey(e => e.BookingId).HasName("PK__Bookings__73951AED909C612B");

            entity.HasIndex(e => new { e.CourtId, e.StartDateTime, e.EndDateTime }, "IX_Bookings_CourtTime");

            entity.HasIndex(e => new { e.CustomerId, e.CreatedAt }, "IX_Bookings_Customer");

            entity.HasIndex(e => new { e.FacilityId, e.StartDateTime }, "IX_Bookings_Facility");

            entity.HasIndex(e => new { e.Status, e.HoldExpiresAt }, "IX_Bookings_StatusExpiry");

            entity.HasIndex(e => new { e.BookingId, e.CourtId }, "UQ_Bookings_Court").IsUnique();

            entity.HasIndex(e => new { e.BookingId, e.CustomerId, e.FacilityId }, "UQ_Bookings_CustomerFacility").IsUnique().HasFilter(null);

            entity.HasIndex(e => new { e.BookingId, e.FacilityId }, "UQ_Bookings_Facility").IsUnique();

            entity.HasIndex(e => e.BookingCode, "UQ__Bookings__C6E56BD5011FCF4D").IsUnique();

            entity.Property(e => e.ActualCheckIn).HasPrecision(0);
            entity.Property(e => e.ActualCheckOut).HasPrecision(0);
            entity.Property(e => e.BookingCode)
                .HasMaxLength(30)
                .IsUnicode(false);
            entity.Property(e => e.BookingSource)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.CancelReason).HasMaxLength(500);
            entity.Property(e => e.CancellationFee).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.CancelledAt).HasPrecision(0);
            entity.Property(e => e.CourtAmount).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.CreatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.CustomerId).IsRequired(false);
            entity.Property(e => e.CustomerName).HasMaxLength(100);
            entity.Property(e => e.CustomerPhone)
                .HasMaxLength(15)
                .IsUnicode(false);
            entity.Property(e => e.DepositPercent).HasColumnType("decimal(5, 2)");
            entity.Property(e => e.DepositRequired).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.EndDateTime).HasPrecision(0);
            entity.Property(e => e.ExtensionAmount).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.HoldExpiresAt).HasPrecision(0);
            entity.Property(e => e.Note).HasMaxLength(500);
            entity.Property(e => e.RowVersion)
                .IsRowVersion()
                .IsConcurrencyToken();
            entity.Property(e => e.ServiceAmount).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.StartDateTime).HasPrecision(0);
            entity.Property(e => e.Status)
                .HasMaxLength(30)
                .IsUnicode(false);
            entity.Property(e => e.UpdatedAt).HasPrecision(0);

            entity.HasOne(d => d.CancelledByNavigation).WithMany(p => p.BookingCancelledByNavigations)
                .HasForeignKey(d => d.CancelledBy)
                .HasConstraintName("FK__Bookings__Cancel__2CF2ADDF");

            entity.HasOne(d => d.CreatedByNavigation).WithMany(p => p.BookingCreatedByNavigations)
                .HasForeignKey(d => d.CreatedBy)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Bookings__Create__2DE6D218");

            entity.HasOne(d => d.Customer).WithMany(p => p.BookingCustomers)
                .HasForeignKey(d => d.CustomerId)
                .HasConstraintName("FK__Bookings__Custom__29221CFB");

            entity.HasOne(d => d.Facility).WithMany(p => p.Bookings)
                .HasForeignKey(d => d.FacilityId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Bookings__Facili__282DF8C2");

            entity.HasOne(d => d.Court).WithMany(p => p.Bookings)
                .HasPrincipalKey(p => new { p.CourtId, p.FacilityId })
                .HasForeignKey(d => new { d.CourtId, d.FacilityId })
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Bookings_CourtFacility");
        });

        modelBuilder.Entity<BookingPriceDetail>(entity =>
        {
            entity.HasKey(e => e.PriceDetailId).HasName("PK__BookingP__F6F0A0CF769BF19E");

            entity.HasIndex(e => new { e.BookingId, e.StartDateTime }, "IX_PriceDetails_Booking");

            entity.Property(e => e.Amount).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.CreatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.EndDateTime).HasPrecision(0);
            entity.Property(e => e.PricePerHour).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.PriceType)
                .HasMaxLength(20)
                .IsUnicode(false)
                .HasDefaultValue("Original");
            entity.Property(e => e.StartDateTime).HasPrecision(0);

            entity.HasOne(d => d.Booking).WithMany(p => p.BookingPriceDetails)
                .HasPrincipalKey(p => new { p.BookingId, p.CourtId })
                .HasForeignKey(d => new { d.BookingId, d.CourtId })
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_PriceDetails_BookingCourt");

            entity.HasOne(d => d.CourtPricingRule).WithMany(p => p.BookingPriceDetails)
                .HasPrincipalKey(p => new { p.PricingRuleId, p.CourtId })
                .HasForeignKey(d => new { d.PricingRuleId, d.CourtId })
                .HasConstraintName("FK_PriceDetails_RuleCourt");
        });

        modelBuilder.Entity<BookingService>(entity =>
        {
            entity.HasKey(e => e.BookingServiceId).HasName("PK__BookingS__43F55CB1E8B55B20");

            entity.HasIndex(e => e.BookingId, "IX_BookingServices_Booking");

            entity.Property(e => e.AddedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.Amount)
                .HasComputedColumnSql("(CONVERT([decimal](18,2),[Quantity]*[UnitPrice]))", true)
                .HasColumnType("decimal(18, 2)");
            entity.Property(e => e.Note).HasMaxLength(255);
            entity.Property(e => e.ServiceName).HasMaxLength(150);
            entity.Property(e => e.ServiceType)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.UnitPrice).HasColumnType("decimal(18, 2)");

            entity.HasOne(d => d.AddedByNavigation).WithMany(p => p.BookingServices)
                .HasForeignKey(d => d.AddedBy)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__BookingSe__Added__55009F39");

            entity.HasOne(d => d.Booking).WithMany(p => p.BookingServices)
                .HasPrincipalKey(p => new { p.BookingId, p.FacilityId })
                .HasForeignKey(d => new { d.BookingId, d.FacilityId })
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_BookingServices_BookingFacility");

            entity.HasOne(d => d.Service).WithMany(p => p.BookingServices)
                .HasPrincipalKey(p => new { p.ServiceId, p.FacilityId })
                .HasForeignKey(d => new { d.ServiceId, d.FacilityId })
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_BookingServices_ServiceFacility");
        });

        modelBuilder.Entity<BookingStatusHistory>(entity =>
        {
            entity.HasKey(e => e.HistoryId).HasName("PK__BookingS__4D7B4ABD78C6E382");

            entity.HasIndex(e => new { e.BookingId, e.ChangedAt }, "IX_StatusHistories_Booking");

            entity.Property(e => e.ChangedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.NewStatus)
                .HasMaxLength(30)
                .IsUnicode(false);
            entity.Property(e => e.OldStatus)
                .HasMaxLength(30)
                .IsUnicode(false);
            entity.Property(e => e.Reason).HasMaxLength(500);

            entity.HasOne(d => d.Booking).WithMany(p => p.BookingStatusHistories)
                .HasForeignKey(d => d.BookingId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__BookingSt__Booki__43D61337");

            entity.HasOne(d => d.ChangedByNavigation).WithMany(p => p.BookingStatusHistories)
                .HasForeignKey(d => d.ChangedBy)
                .HasConstraintName("FK__BookingSt__Chang__44CA3770");
        });

        modelBuilder.Entity<Complaint>(entity =>
        {
            entity.HasKey(e => e.ComplaintId).HasName("PK__Complain__740D898F6B1A876B");

            entity.HasIndex(e => new { e.Status, e.CreatedAt }, "IX_Complaints_Status");

            entity.Property(e => e.CreatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.EvidenceUrl).HasMaxLength(500);
            entity.Property(e => e.ResolvedAt).HasPrecision(0);
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .IsUnicode(false)
                .HasDefaultValue("Pending");
            entity.Property(e => e.Title).HasMaxLength(200);

            entity.HasOne(d => d.Customer).WithMany(p => p.ComplaintCustomers)
                .HasForeignKey(d => d.CustomerId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Complaint__Custo__6AEFE058");

            entity.HasOne(d => d.Facility).WithMany(p => p.Complaints)
                .HasForeignKey(d => d.FacilityId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Complaint__Facil__6BE40491");

            entity.HasOne(d => d.ResolvedByNavigation).WithMany(p => p.ComplaintResolvedByNavigations)
                .HasForeignKey(d => d.ResolvedBy)
                .HasConstraintName("FK__Complaint__Resol__6DCC4D03");

            entity.HasOne(d => d.Booking).WithMany(p => p.Complaints)
                .HasForeignKey(d => d.BookingId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Complaints_BookingCustomerFacility");
        });

        modelBuilder.Entity<Court>(entity =>
        {
            entity.HasKey(e => e.CourtId).HasName("PK__Courts__C3A67C9A3CB8D02A");

            entity.HasIndex(e => new { e.CategoryId, e.Status }, "IX_Courts_Category");

            entity.HasIndex(e => new { e.FacilityId, e.Status }, "IX_Courts_Facility");

            entity.HasIndex(e => new { e.FacilityId, e.CourtCode }, "UQ_Courts_Code").IsUnique();

            entity.HasIndex(e => new { e.CourtId, e.FacilityId }, "UQ_Courts_Facility").IsUnique();

            entity.Property(e => e.BasePrice).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.OpeningTime).HasColumnType("time(0)");
            entity.Property(e => e.ClosingTime).HasColumnType("time(0)");
            entity.Property(e => e.CourtCode)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.CourtName).HasMaxLength(100);
            entity.Property(e => e.CourtSize).HasMaxLength(50);
            entity.Property(e => e.CreatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.Description).HasMaxLength(500);
            entity.Property(e => e.IsIndoor).HasDefaultValue(true);
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .IsUnicode(false)
                .HasDefaultValue("Active");
            entity.Property(e => e.SurfaceType).HasMaxLength(100);
            entity.Property(e => e.UpdatedAt).HasPrecision(0);

            entity.HasOne(d => d.Category).WithMany(p => p.Courts)
                .HasForeignKey(d => d.CategoryId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Courts__Category__02FC7413");

            entity.HasOne(d => d.Facility).WithMany(p => p.Courts)
                .HasForeignKey(d => d.FacilityId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Courts__Facility__02084FDA");
        });

        modelBuilder.Entity<CourtImage>(entity =>
        {
            entity.HasKey(e => e.ImageId).HasName("PK__CourtIma__7516F70C7CF5488D");

            entity.HasIndex(e => new { e.CourtId, e.DisplayOrder }, "IX_CourtImages_Order");

            entity.HasIndex(e => e.CourtId, "UX_CourtImages_Primary")
                .IsUnique()
                .HasFilter("([IsPrimary]=(1))");

            entity.Property(e => e.ImageUrl).HasMaxLength(500);
            entity.Property(e => e.UploadedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");

            entity.HasOne(d => d.Court).WithMany(p => p.CourtImages)
                .HasForeignKey(d => d.CourtId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__CourtImag__Court__0B91BA14");
        });

        modelBuilder.Entity<CourtMaintenanceSchedule>(entity =>
        {
            entity.HasKey(e => e.MaintenanceId).HasName("PK__CourtMai__E60542D5BFB7AEA7");

            entity.HasIndex(e => new { e.CourtId, e.StartDateTime, e.EndDateTime }, "IX_Maintenance_CourtTime");

            entity.Property(e => e.CompletedAt).HasPrecision(0);
            entity.Property(e => e.CreatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.EndDateTime).HasPrecision(0);
            entity.Property(e => e.Reason).HasMaxLength(500);
            entity.Property(e => e.StartDateTime).HasPrecision(0);
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .IsUnicode(false)
                .HasDefaultValue("Scheduled");

            entity.HasOne(d => d.Court).WithMany(p => p.CourtMaintenanceSchedules)
                .HasForeignKey(d => d.CourtId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__CourtMain__Court__1BC821DD");

            entity.HasOne(d => d.CreatedByNavigation).WithMany(p => p.CourtMaintenanceSchedules)
                .HasForeignKey(d => d.CreatedBy)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__CourtMain__Creat__1DB06A4F");
        });

        modelBuilder.Entity<CourtPricingRule>(entity =>
        {
            entity.HasKey(e => e.PricingRuleId).HasName("PK__CourtPri__496D8E706DF0C64A");

            entity.HasIndex(e => new { e.CourtId, e.IsActive, e.RuleType, e.DayOfWeek, e.SpecialDate, e.EffectiveFrom }, "IX_PricingRules_Court");

            entity.HasIndex(e => new { e.PricingRuleId, e.CourtId }, "UQ_PricingRules_Court").IsUnique();

            entity.Property(e => e.CreatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.EndTime).HasPrecision(0);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.PricePerHour).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.RuleName).HasMaxLength(100);
            entity.Property(e => e.RuleType)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.StartTime).HasPrecision(0);

            entity.HasOne(d => d.Court).WithMany(p => p.CourtPricingRules)
                .HasForeignKey(d => d.CourtId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__CourtPric__Court__1332DBDC");
        });

        modelBuilder.Entity<Facility>(entity =>
        {
            entity.HasKey(e => e.FacilityId).HasName("PK__Faciliti__5FB08A7492EFB000");

            entity.HasIndex(e => new { e.Province, e.Ward, e.Status }, "IX_Facilities_Location");

            entity.HasIndex(e => new { e.OwnerId, e.Status }, "IX_Facilities_Owner");

            entity.HasIndex(e => e.FacilityCode, "UQ__Faciliti__A8E74D76C118350F").IsUnique();

            entity.HasIndex(e => e.ApplicationId, "UQ__Faciliti__C93A4C98E9566CC7").IsUnique();

            entity.Property(e => e.Address).HasMaxLength(300);
            entity.Property(e => e.BankAccountName).HasMaxLength(150);
            entity.Property(e => e.BankAccountNumber)
                .HasMaxLength(30)
                .IsUnicode(false);
            entity.Property(e => e.BankName).HasMaxLength(100);
            entity.Property(e => e.ClosingTime)
                .HasPrecision(0)
                .HasDefaultValue(new TimeOnly(22, 0, 0));
            entity.Property(e => e.CoverImageUrl).HasMaxLength(500);
            entity.Property(e => e.CreatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.Email).HasMaxLength(254);
            entity.Property(e => e.FacilityCode)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.FacilityName).HasMaxLength(150);
            entity.Property(e => e.OpeningTime)
                .HasPrecision(0)
                .HasDefaultValue(new TimeOnly(6, 0, 0));
            entity.Property(e => e.PhoneNumber)
                .HasMaxLength(15)
                .IsUnicode(false);
            entity.Property(e => e.Province).HasMaxLength(100);
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .IsUnicode(false)
                .HasDefaultValue("Approved");
            entity.Property(e => e.SuspensionReason).HasMaxLength(500);
            entity.Property(e => e.UpdatedAt).HasPrecision(0);
            entity.Property(e => e.Ward).HasMaxLength(100);

            entity.HasOne(d => d.Owner).WithMany(p => p.Facilities)
                .HasForeignKey(d => d.OwnerId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Facilitie__Owner__52593CB8");

            entity.HasOne(d => d.OwnerApplication).WithMany(p => p.Facilities)
                .HasPrincipalKey(p => new { p.ApplicationId, p.ApplicantId })
                .HasForeignKey(d => new { d.ApplicationId, d.OwnerId })
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Facilities_ApplicationOwner");
        });

        modelBuilder.Entity<FacilityPolicy>(entity =>
        {
            entity.HasKey(e => e.PolicyId).HasName("PK__Facility__2E1339A486BB70B7");

            entity.HasIndex(e => e.FacilityId, "UQ__Facility__5FB08A75DC3B0ED0").IsUnique();

            // Send explicit zero values for policy settings that permit zero.
            entity.Property(e => e.DepositPercent)
                .HasDefaultValue(30m)
                .HasColumnType("decimal(5, 2)")
                .ValueGeneratedNever();
            entity.Property(e => e.EarlyCheckInMinutes).HasDefaultValue(15).ValueGeneratedNever();
            entity.Property(e => e.FreeCancelHours).HasDefaultValue(24).ValueGeneratedNever();
            entity.Property(e => e.HoldMinutes).HasDefaultValue(30);
            entity.Property(e => e.MaxAdvanceDays).HasDefaultValue(30).ValueGeneratedNever();
            entity.Property(e => e.MaxBookingMinutes).HasDefaultValue(360);
            entity.Property(e => e.MinBookingMinutes).HasDefaultValue(60);
            entity.Property(e => e.NoShowMinutes).HasDefaultValue(30).ValueGeneratedNever();
            entity.Property(e => e.PartialCancelHours).HasDefaultValue(6).ValueGeneratedNever();
            entity.Property(e => e.PartialRefundPercent)
                .HasDefaultValue(50m)
                .HasColumnType("decimal(5, 2)")
                .ValueGeneratedNever();
            entity.Property(e => e.SlotMinutes).HasDefaultValue(30);
            entity.Property(e => e.UpdatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.VerificationMinutes).HasDefaultValue(30);

            entity.HasOne(d => d.Facility).WithOne(p => p.FacilityPolicy)
                .HasForeignKey<FacilityPolicy>(d => d.FacilityId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__FacilityP__Facil__693CA210");
        });

        modelBuilder.Entity<FacilityStaff>(entity =>
        {
            entity.HasKey(e => e.FacilityStaffId).HasName("PK__Facility__D1481A3805C6FF25");

            entity.HasIndex(e => new { e.UserId, e.Status }, "IX_FacilityStaffs_User");

            entity.HasIndex(e => new { e.FacilityId, e.EmployeeCode }, "UQ_FacilityStaffs_Code").IsUnique();

            entity.HasIndex(e => new { e.FacilityId, e.UserId }, "UQ_FacilityStaffs_User").IsUnique();

            entity.Property(e => e.EmployeeCode)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.EndedAt).HasPrecision(0);
            entity.Property(e => e.JoinedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.Position).HasMaxLength(100);
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .IsUnicode(false)
                .HasDefaultValue("Active");

            entity.HasOne(d => d.CreatedByNavigation).WithMany(p => p.FacilityStaffCreatedByNavigations)
                .HasForeignKey(d => d.CreatedBy)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__FacilityS__Creat__6383C8BA");

            entity.HasOne(d => d.Facility).WithMany(p => p.FacilityStaffs)
                .HasForeignKey(d => d.FacilityId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__FacilityS__Facil__5FB337D6");

            entity.HasOne(d => d.User).WithMany(p => p.FacilityStaffUsers)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__FacilityS__UserI__60A75C0F");
        });

        modelBuilder.Entity<OwnerApplication>(entity =>
        {
            entity.HasKey(e => e.ApplicationId).HasName("PK__OwnerApp__C93A4C99E082AAC5");

            entity.HasIndex(e => new { e.ApplicantId, e.SubmittedAt }, "IX_Applications_Applicant");

            entity.HasIndex(e => new { e.Status, e.SubmittedAt }, "IX_Applications_Status");

            entity.HasIndex(e => new { e.ApplicationId, e.ApplicantId }, "UQ_Applications_Applicant").IsUnique();

            entity.Property(e => e.Address).HasMaxLength(300);
            entity.Property(e => e.ContactEmail).HasMaxLength(254);
            entity.Property(e => e.ContactPhone)
                .HasMaxLength(15)
                .IsUnicode(false);
            entity.Property(e => e.FacilityName).HasMaxLength(150);
            entity.Property(e => e.Province).HasMaxLength(100);
            entity.Property(e => e.RejectionReason).HasMaxLength(500);
            entity.Property(e => e.ReviewedAt).HasPrecision(0);
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .IsUnicode(false)
                .HasDefaultValue("Pending");
            entity.Property(e => e.SubmittedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.VerificationDocumentUrl).HasMaxLength(500);
            entity.Property(e => e.Ward).HasMaxLength(100);

            entity.HasOne(d => d.Applicant).WithMany(p => p.OwnerApplicationApplicants)
                .HasForeignKey(d => d.ApplicantId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__OwnerAppl__Appli__48CFD27E");

            entity.HasOne(d => d.ReviewedByNavigation).WithMany(p => p.OwnerApplicationReviewedByNavigations)
                .HasForeignKey(d => d.ReviewedBy)
                .HasConstraintName("FK__OwnerAppl__Revie__4BAC3F29");
        });

        modelBuilder.Entity<Payment>(entity =>
        {
            entity.HasKey(e => e.PaymentId).HasName("PK__Payments__9B556A389AA8CA72");
            entity.HasIndex(e => e.TransactionReference, "UX_Payments_ConfirmedReference").IsUnique()
                .HasFilter("[Status] = 'Confirmed' AND [TransactionReference] IS NOT NULL");

            entity.HasIndex(e => new { e.BookingId, e.Status }, "IX_Payments_Booking");

            entity.HasIndex(e => new { e.OccurredAt, e.Status }, "IX_Payments_OccurredAt");

            entity.HasIndex(e => new { e.RelatedPaymentId, e.Status }, "IX_Payments_Related");

            entity.HasIndex(e => new { e.PaymentId, e.BookingId }, "UQ_Payments_Booking").IsUnique();

            entity.HasIndex(e => e.PaymentCode, "UQ__Payments__106D3BA8F0DCB885").IsUnique();

            entity.Property(e => e.Amount).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.ConfirmedAt).HasPrecision(0);
            entity.Property(e => e.CreatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.Note).HasMaxLength(500);
            entity.Property(e => e.OccurredAt).HasPrecision(0);
            entity.Property(e => e.PaymentCode)
                .HasMaxLength(30)
                .IsUnicode(false);
            entity.Property(e => e.PaymentMethod)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.PaymentType)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.ProofImageUrl).HasMaxLength(500);
            entity.Property(e => e.RecipientAccountName).HasMaxLength(150);
            entity.Property(e => e.RecipientAccountNumber)
                .HasMaxLength(30)
                .IsUnicode(false);
            entity.Property(e => e.RecipientBankName).HasMaxLength(100);
            entity.Property(e => e.RowVersion)
                .IsRowVersion()
                .IsConcurrencyToken();
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .IsUnicode(false)
                .HasDefaultValue("Pending");
            entity.Property(e => e.TransactionReference)
                .HasMaxLength(100)
                .IsUnicode(false);

            entity.HasOne(d => d.Booking).WithMany(p => p.Payments)
                .HasForeignKey(d => d.BookingId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Payments__Bookin__5E8A0973");

            entity.HasOne(d => d.ConfirmedByNavigation).WithMany(p => p.PaymentConfirmedByNavigations)
                .HasForeignKey(d => d.ConfirmedBy)
                .HasConstraintName("FK__Payments__Confir__625A9A57");

            entity.HasOne(d => d.CreatedByNavigation).WithMany(p => p.PaymentCreatedByNavigations)
                .HasForeignKey(d => d.CreatedBy)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Payments__Create__607251E5");

            entity.HasOne(d => d.PaymentNavigation).WithMany(p => p.InversePaymentNavigation)
                .HasPrincipalKey(p => new { p.PaymentId, p.BookingId })
                .HasForeignKey(d => new { d.RelatedPaymentId, d.BookingId })
                .HasConstraintName("FK_Payments_Related");
        });

        modelBuilder.Entity<Role>(entity =>
        {
            entity.HasKey(e => e.RoleId).HasName("PK__Roles__8AFACE1A0B8C6F0D");

            entity.HasIndex(e => e.RoleName, "UQ__Roles__8A2B6160E19E8707").IsUnique();

            entity.Property(e => e.Description).HasMaxLength(255);
            entity.Property(e => e.RoleName)
                .HasMaxLength(30)
                .IsUnicode(false);
        });

        modelBuilder.Entity<Service>(entity =>
        {
            entity.HasKey(e => e.ServiceId).HasName("PK__Services__C51BB00A302B804A");

            entity.HasIndex(e => new { e.FacilityId, e.IsActive }, "IX_Services_Facility");

            entity.HasIndex(e => new { e.FacilityId, e.ServiceCode }, "UQ_Services_Code").IsUnique();

            entity.HasIndex(e => new { e.ServiceId, e.FacilityId }, "UQ_Services_Facility").IsUnique();

            entity.Property(e => e.CreatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.Description).HasMaxLength(500);
            entity.Property(e => e.ImageUrl).HasMaxLength(500);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.ServiceCode)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.ServiceName).HasMaxLength(150);
            entity.Property(e => e.ServiceType)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.Unit).HasMaxLength(30);
            entity.Property(e => e.UnitPrice).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.UpdatedAt).HasPrecision(0);

            entity.HasOne(d => d.Facility).WithMany(p => p.Services)
                .HasForeignKey(d => d.FacilityId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Services__Facili__4D5F7D71");
        });

        modelBuilder.Entity<SportCategory>(entity =>
        {
            entity.HasKey(e => e.CategoryId).HasName("PK__SportCat__19093A0BF0B20276");

            entity.HasIndex(e => e.CategoryName, "UQ__SportCat__8517B2E0C71075F2").IsUnique();

            entity.Property(e => e.CategoryName).HasMaxLength(100);
            entity.Property(e => e.CreatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.Description).HasMaxLength(500);
            entity.Property(e => e.ImageUrl).HasMaxLength(500);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(e => e.UserId).HasName("PK__Users__1788CC4CE2649BD4");

            entity.HasIndex(e => e.Email, "UQ__Users__A9D105348D57B41F").IsUnique();

            entity.Property(e => e.AvatarUrl).HasMaxLength(500);
            entity.Property(e => e.CreatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.Email)
                .HasMaxLength(254)
                .UseCollation("Latin1_General_100_CI_AS");
            entity.Property(e => e.FullName).HasMaxLength(100);
            entity.Property(e => e.LastLoginAt).HasPrecision(0);
            entity.Property(e => e.PasswordHash).HasMaxLength(500);
            entity.Property(e => e.PhoneNumber)
                .HasMaxLength(15)
                .IsUnicode(false);
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .IsUnicode(false)
                .HasDefaultValue("Active");
            entity.Property(e => e.UpdatedAt).HasPrecision(0);
        });

        modelBuilder.Entity<UserRole>(entity =>
        {
            entity.HasKey(e => new { e.UserId, e.RoleId });

            entity.HasIndex(e => new { e.RoleId, e.UserId }, "IX_UserRoles_Role");

            entity.Property(e => e.AssignedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");

            entity.HasOne(d => d.AssignedByNavigation).WithMany(p => p.UserRoleAssignedByNavigations)
                .HasForeignKey(d => d.AssignedBy)
                .HasConstraintName("FK__UserRoles__Assig__44FF419A");

            entity.HasOne(d => d.Role).WithMany(p => p.UserRoles)
                .HasForeignKey(d => d.RoleId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__UserRoles__RoleI__4316F928");

            entity.HasOne(d => d.User).WithMany(p => p.UserRoleUsers)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__UserRoles__UserI__4222D4EF");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
