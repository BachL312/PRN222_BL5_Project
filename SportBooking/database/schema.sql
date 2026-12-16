USE master;
GO
IF DB_ID(N'SportsBookingDB') IS NULL
    EXEC(N'CREATE DATABASE [SportsBookingDB]');
GO
USE [SportsBookingDB];
GO
SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;

IF DB_NAME() <> N'SportsBookingDB'
    THROW 50001, N'Sai database dich.', 1;
IF EXISTS (SELECT 1 FROM sys.objects WHERE is_ms_shipped = 0 AND type IN ('U','V','P','FN','IF','TF','SN'))
    THROW 50000, N'Database khong rong. Dung script.', 1;

CREATE TABLE dbo.Roles (
    RoleId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    RoleName VARCHAR(30) NOT NULL UNIQUE,
    Description NVARCHAR(255) NULL
);

CREATE TABLE dbo.Users (
    UserId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    FullName NVARCHAR(100) NOT NULL,
    Email NVARCHAR(254) COLLATE Latin1_General_100_CI_AS NOT NULL UNIQUE,
    PasswordHash NVARCHAR(500) NOT NULL,
    PhoneNumber VARCHAR(15) NOT NULL,
    AvatarUrl NVARCHAR(500) NULL,
    Status VARCHAR(20) NOT NULL DEFAULT 'Active',
    CreatedAt DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAt DATETIME2(0) NULL,
    LastLoginAt DATETIME2(0) NULL,
    CONSTRAINT CK_Users_Status CHECK (Status IN ('Active','Locked','Inactive')),
    CONSTRAINT CK_Users_Name CHECK (LEN(LTRIM(RTRIM(FullName))) > 0),
    CONSTRAINT CK_Users_Email CHECK (LEN(LTRIM(RTRIM(Email))) > 0)
);

CREATE TABLE dbo.UserRoles (
    UserId INT NOT NULL REFERENCES dbo.Users(UserId),
    RoleId INT NOT NULL REFERENCES dbo.Roles(RoleId),
    AssignedAt DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    AssignedBy INT NULL REFERENCES dbo.Users(UserId),
    CONSTRAINT PK_UserRoles PRIMARY KEY (UserId, RoleId)
);

CREATE TABLE dbo.OwnerApplications (
    ApplicationId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ApplicantId INT NOT NULL REFERENCES dbo.Users(UserId),
    FacilityName NVARCHAR(150) NOT NULL,
    Address NVARCHAR(300) NOT NULL,
    Province NVARCHAR(100) NOT NULL,
    Ward NVARCHAR(100) NOT NULL,
    ContactPhone VARCHAR(15) NOT NULL,
    ContactEmail NVARCHAR(254) NOT NULL,
    Description NVARCHAR(MAX) NULL,
    VerificationDocumentUrl NVARCHAR(500) NULL,
    Status VARCHAR(20) NOT NULL DEFAULT 'Pending',
    SubmittedAt DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ReviewedBy INT NULL REFERENCES dbo.Users(UserId),
    ReviewedAt DATETIME2(0) NULL,
    RejectionReason NVARCHAR(500) NULL,
    CONSTRAINT UQ_Applications_Applicant UNIQUE (ApplicationId, ApplicantId),
    CONSTRAINT CK_Applications_Status CHECK (Status IN ('Pending','Approved','Rejected')),
    CONSTRAINT CK_Applications_Review CHECK (
        (Status='Pending' AND ReviewedBy IS NULL AND ReviewedAt IS NULL AND RejectionReason IS NULL)
        OR (Status='Approved' AND ReviewedBy IS NOT NULL AND ReviewedAt IS NOT NULL AND RejectionReason IS NULL)
        OR (Status='Rejected' AND ReviewedBy IS NOT NULL AND ReviewedAt IS NOT NULL AND RejectionReason IS NOT NULL AND LEN(LTRIM(RTRIM(RejectionReason)))>0)
    )
);

CREATE TABLE dbo.Facilities (
    FacilityId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    OwnerId INT NOT NULL REFERENCES dbo.Users(UserId),
    ApplicationId INT NOT NULL UNIQUE,
    FacilityCode VARCHAR(20) NOT NULL UNIQUE,
    FacilityName NVARCHAR(150) NOT NULL,
    Description NVARCHAR(MAX) NULL,
    Address NVARCHAR(300) NOT NULL,
    Province NVARCHAR(100) NOT NULL,
    Ward NVARCHAR(100) NOT NULL,
    PhoneNumber VARCHAR(15) NOT NULL,
    Email NVARCHAR(254) NOT NULL,
    OpeningTime TIME(0) NOT NULL DEFAULT '06:00:00',
    ClosingTime TIME(0) NOT NULL DEFAULT '22:00:00',
    CoverImageUrl NVARCHAR(500) NULL,
    BankName NVARCHAR(100) NULL,
    BankAccountNumber VARCHAR(30) NULL,
    BankAccountName NVARCHAR(150) NULL,
    Status VARCHAR(20) NOT NULL DEFAULT 'Approved',
    SuspensionReason NVARCHAR(500) NULL,
    CreatedAt DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAt DATETIME2(0) NULL,
    CONSTRAINT FK_Facilities_ApplicationOwner FOREIGN KEY (ApplicationId, OwnerId) REFERENCES dbo.OwnerApplications(ApplicationId, ApplicantId),
    CONSTRAINT CK_Facilities_Hours CHECK (OpeningTime < ClosingTime),
    CONSTRAINT CK_Facilities_Status CHECK (Status IN ('Approved','Active','Inactive','Suspended')),
    CONSTRAINT CK_Facilities_Suspension CHECK (Status <> 'Suspended' OR (SuspensionReason IS NOT NULL AND LEN(LTRIM(RTRIM(SuspensionReason)))>0)),
    CONSTRAINT CK_Facilities_Bank CHECK ((BankName IS NULL AND BankAccountNumber IS NULL AND BankAccountName IS NULL) OR (BankName IS NOT NULL AND BankAccountNumber IS NOT NULL AND BankAccountName IS NOT NULL))
);

CREATE TABLE dbo.FacilityStaffs (
    FacilityStaffId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    FacilityId INT NOT NULL REFERENCES dbo.Facilities(FacilityId),
    UserId INT NOT NULL REFERENCES dbo.Users(UserId),
    EmployeeCode VARCHAR(20) NOT NULL,
    Position NVARCHAR(100) NULL,
    Status VARCHAR(20) NOT NULL DEFAULT 'Active',
    JoinedAt DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    EndedAt DATETIME2(0) NULL,
    CreatedBy INT NOT NULL REFERENCES dbo.Users(UserId),
    CONSTRAINT UQ_FacilityStaffs_User UNIQUE (FacilityId, UserId),
    CONSTRAINT UQ_FacilityStaffs_Code UNIQUE (FacilityId, EmployeeCode),
    CONSTRAINT CK_FacilityStaffs_Status CHECK (Status IN ('Active','Suspended','Resigned')),
    CONSTRAINT CK_FacilityStaffs_End CHECK ((Status='Resigned' AND EndedAt IS NOT NULL AND EndedAt >= JoinedAt) OR (Status IN ('Active','Suspended') AND EndedAt IS NULL))
);

CREATE TABLE dbo.FacilityPolicies (
    PolicyId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    FacilityId INT NOT NULL UNIQUE REFERENCES dbo.Facilities(FacilityId),
    DepositPercent DECIMAL(5,2) NOT NULL DEFAULT 30,
    MinBookingMinutes INT NOT NULL DEFAULT 60,
    MaxBookingMinutes INT NOT NULL DEFAULT 360,
    SlotMinutes INT NOT NULL DEFAULT 30,
    MaxAdvanceDays INT NOT NULL DEFAULT 30,
    HoldMinutes INT NOT NULL DEFAULT 30,
    VerificationMinutes INT NOT NULL DEFAULT 30,
    FreeCancelHours INT NOT NULL DEFAULT 24,
    PartialCancelHours INT NOT NULL DEFAULT 6,
    PartialRefundPercent DECIMAL(5,2) NOT NULL DEFAULT 50,
    NoShowMinutes INT NOT NULL DEFAULT 30,
    EarlyCheckInMinutes INT NOT NULL DEFAULT 15,
    UpdatedAt DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT CK_Policies_Percent CHECK (DepositPercent BETWEEN 0 AND 100 AND PartialRefundPercent BETWEEN 0 AND 100),
    CONSTRAINT CK_Policies_Duration CHECK (SlotMinutes IN (30,60) AND MinBookingMinutes > 0 AND MaxBookingMinutes >= MinBookingMinutes AND MaxBookingMinutes <= 1440 AND MinBookingMinutes % NULLIF(SlotMinutes,0) = 0 AND MaxBookingMinutes % NULLIF(SlotMinutes,0) = 0),
    CONSTRAINT CK_Policies_Windows CHECK (MaxAdvanceDays >= 0 AND HoldMinutes > 0 AND VerificationMinutes > 0 AND FreeCancelHours >= PartialCancelHours AND PartialCancelHours >= 0 AND NoShowMinutes >= 0 AND EarlyCheckInMinutes >= 0)
);

CREATE TABLE dbo.SportCategories (
    CategoryId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    CategoryName NVARCHAR(100) NOT NULL UNIQUE,
    Description NVARCHAR(500) NULL,
    ImageUrl NVARCHAR(500) NULL,
    IsActive BIT NOT NULL DEFAULT 1,
    CreatedAt DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME()
);

CREATE TABLE dbo.Courts (
    CourtId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    FacilityId INT NOT NULL REFERENCES dbo.Facilities(FacilityId),
    CategoryId INT NOT NULL REFERENCES dbo.SportCategories(CategoryId),
    CourtCode VARCHAR(20) NOT NULL,
    CourtName NVARCHAR(100) NOT NULL,
    Description NVARCHAR(500) NULL,
    CourtSize NVARCHAR(50) NULL,
    SurfaceType NVARCHAR(100) NULL,
    IsIndoor BIT NOT NULL DEFAULT 1,
    Capacity INT NULL,
    BasePrice DECIMAL(18,2) NOT NULL,
    Status VARCHAR(20) NOT NULL DEFAULT 'Active',
    CreatedAt DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAt DATETIME2(0) NULL,
    CONSTRAINT UQ_Courts_Code UNIQUE (FacilityId,CourtCode),
    CONSTRAINT UQ_Courts_Facility UNIQUE (CourtId,FacilityId),
    CONSTRAINT CK_Courts_Status CHECK (Status IN ('Active','Inactive','Maintenance')),
    CONSTRAINT CK_Courts_Price CHECK (BasePrice > 0),
    CONSTRAINT CK_Courts_Capacity CHECK (Capacity IS NULL OR Capacity > 0)
);

CREATE TABLE dbo.CourtImages (
    ImageId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    CourtId INT NOT NULL REFERENCES dbo.Courts(CourtId),
    ImageUrl NVARCHAR(500) NOT NULL,
    IsPrimary BIT NOT NULL DEFAULT 0,
    DisplayOrder INT NOT NULL DEFAULT 0,
    UploadedAt DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT CK_CourtImages_Order CHECK (DisplayOrder >= 0)
);

CREATE TABLE dbo.CourtPricingRules (
    PricingRuleId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    CourtId INT NOT NULL REFERENCES dbo.Courts(CourtId),
    RuleName NVARCHAR(100) NOT NULL,
    RuleType VARCHAR(20) NOT NULL,
    DayOfWeek TINYINT NULL,
    SpecialDate DATE NULL,
    StartTime TIME(0) NOT NULL,
    EndTime TIME(0) NOT NULL,
    PricePerHour DECIMAL(18,2) NOT NULL,
    EffectiveFrom DATE NOT NULL,
    EffectiveTo DATE NULL,
    IsActive BIT NOT NULL DEFAULT 1,
    CreatedAt DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT UQ_PricingRules_Court UNIQUE (PricingRuleId,CourtId),
    CONSTRAINT CK_PricingRules_Hours CHECK (StartTime < EndTime),
    CONSTRAINT CK_PricingRules_Price CHECK (PricePerHour > 0),
    CONSTRAINT CK_PricingRules_Effective CHECK (EffectiveTo IS NULL OR EffectiveTo >= EffectiveFrom),
    CONSTRAINT CK_PricingRules_Type CHECK (
        (RuleType='Weekly' AND DayOfWeek IS NOT NULL AND DayOfWeek BETWEEN 0 AND 6 AND SpecialDate IS NULL)
        OR (RuleType='SpecialDate' AND DayOfWeek IS NULL AND SpecialDate IS NOT NULL AND SpecialDate >= EffectiveFrom AND (EffectiveTo IS NULL OR SpecialDate <= EffectiveTo))
    )
);

CREATE TABLE dbo.CourtMaintenanceSchedules (
    MaintenanceId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    CourtId INT NOT NULL REFERENCES dbo.Courts(CourtId),
    StartDateTime DATETIME2(0) NOT NULL,
    EndDateTime DATETIME2(0) NOT NULL,
    Reason NVARCHAR(500) NOT NULL,
    Status VARCHAR(20) NOT NULL DEFAULT 'Scheduled',
    CreatedBy INT NOT NULL REFERENCES dbo.Users(UserId),
    CreatedAt DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CompletedAt DATETIME2(0) NULL,
    CONSTRAINT CK_Maintenance_Time CHECK (StartDateTime < EndDateTime),
    CONSTRAINT CK_Maintenance_Status CHECK (Status IN ('Scheduled','InProgress','Completed','Cancelled')),
    CONSTRAINT CK_Maintenance_Completed CHECK ((Status='Completed' AND CompletedAt IS NOT NULL) OR (Status<>'Completed' AND CompletedAt IS NULL))
);

CREATE TABLE dbo.Bookings (
    BookingId BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    BookingCode VARCHAR(30) NOT NULL UNIQUE,
    FacilityId INT NOT NULL REFERENCES dbo.Facilities(FacilityId),
    CourtId INT NOT NULL,
    CustomerId INT NULL REFERENCES dbo.Users(UserId),
    CustomerName NVARCHAR(100) NOT NULL,
    CustomerPhone VARCHAR(15) NOT NULL,
    BookingSource VARCHAR(20) NOT NULL,
    StartDateTime DATETIME2(0) NOT NULL,
    EndDateTime DATETIME2(0) NOT NULL,
    ActualCheckIn DATETIME2(0) NULL,
    ActualCheckOut DATETIME2(0) NULL,
    CourtAmount DECIMAL(18,2) NOT NULL,
    ExtensionAmount DECIMAL(18,2) NOT NULL DEFAULT 0,
    ServiceAmount DECIMAL(18,2) NOT NULL DEFAULT 0,
    DepositPercent DECIMAL(5,2) NOT NULL,
    DepositRequired DECIMAL(18,2) NOT NULL,
    CancellationFee DECIMAL(18,2) NOT NULL DEFAULT 0,
    PolicySnapshot NVARCHAR(MAX) NOT NULL,
    Status VARCHAR(30) NOT NULL,
    Note NVARCHAR(500) NULL,
    HoldExpiresAt DATETIME2(0) NULL,
    CancelReason NVARCHAR(500) NULL,
    CancelledAt DATETIME2(0) NULL,
    CancelledBy INT NULL REFERENCES dbo.Users(UserId),
    CreatedBy INT NOT NULL REFERENCES dbo.Users(UserId),
    CreatedAt DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAt DATETIME2(0) NULL,
    RowVersion ROWVERSION NOT NULL,
    CONSTRAINT FK_Bookings_CourtFacility FOREIGN KEY (CourtId,FacilityId) REFERENCES dbo.Courts(CourtId,FacilityId),
    CONSTRAINT UQ_Bookings_Facility UNIQUE (BookingId,FacilityId),
    CONSTRAINT UQ_Bookings_Court UNIQUE (BookingId,CourtId),
    CONSTRAINT UQ_Bookings_CustomerFacility UNIQUE (BookingId,CustomerId,FacilityId),
    CONSTRAINT CK_Bookings_Source CHECK (BookingSource IN ('Online','WalkIn','Phone') AND (BookingSource <> 'Online' OR CustomerId IS NOT NULL)),
    CONSTRAINT CK_Bookings_Time CHECK (StartDateTime < EndDateTime AND CONVERT(date,DATEADD(HOUR,7,StartDateTime)) = CONVERT(date,DATEADD(HOUR,7,EndDateTime))),
    CONSTRAINT CK_Bookings_Amounts CHECK (CourtAmount >= 0 AND ExtensionAmount >= 0 AND ServiceAmount >= 0 AND DepositPercent BETWEEN 0 AND 100 AND DepositRequired >= 0 AND DepositRequired <= CourtAmount AND CancellationFee >= 0),
    CONSTRAINT CK_Bookings_Snapshot CHECK (ISJSON(PolicySnapshot)=1),
    CONSTRAINT CK_Bookings_Status CHECK (Status IN ('PendingDeposit','PendingVerification','Confirmed','CheckedIn','AwaitingPayment','Completed','Cancelled','Expired','NoShow')),
    CONSTRAINT CK_Bookings_Hold CHECK (Status NOT IN ('PendingDeposit','PendingVerification') OR (HoldExpiresAt IS NOT NULL AND HoldExpiresAt <= StartDateTime AND DepositRequired > 0)),
    CONSTRAINT CK_Bookings_Checkout CHECK (ActualCheckOut IS NULL OR (ActualCheckIn IS NOT NULL AND ActualCheckOut >= ActualCheckIn)),
    CONSTRAINT CK_Bookings_Operation CHECK (
        (Status='CheckedIn' AND ActualCheckIn IS NOT NULL AND ActualCheckOut IS NULL)
        OR (Status IN ('AwaitingPayment','Completed') AND ActualCheckIn IS NOT NULL AND ActualCheckOut IS NOT NULL)
        OR (Status IN ('PendingDeposit','PendingVerification','Confirmed','Cancelled','Expired','NoShow') AND ActualCheckIn IS NULL AND ActualCheckOut IS NULL)
    ),
    CONSTRAINT CK_Bookings_Cancel CHECK (Status <> 'Cancelled' OR (CancelledAt IS NOT NULL AND CancelReason IS NOT NULL AND LEN(LTRIM(RTRIM(CancelReason))) > 0))
);

CREATE TABLE dbo.BookingPriceDetails (
    PriceDetailId BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    BookingId BIGINT NOT NULL,
    CourtId INT NOT NULL,
    PricingRuleId INT NULL,
    PriceType VARCHAR(20) NOT NULL DEFAULT 'Original',
    StartDateTime DATETIME2(0) NOT NULL,
    EndDateTime DATETIME2(0) NOT NULL,
    DurationMinutes INT NOT NULL,
    PricePerHour DECIMAL(18,2) NOT NULL,
    Amount DECIMAL(18,2) NOT NULL,
    CreatedAt DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_PriceDetails_BookingCourt FOREIGN KEY (BookingId,CourtId) REFERENCES dbo.Bookings(BookingId,CourtId),
    CONSTRAINT FK_PriceDetails_RuleCourt FOREIGN KEY (PricingRuleId,CourtId) REFERENCES dbo.CourtPricingRules(PricingRuleId,CourtId),
    CONSTRAINT CK_PriceDetails_Type CHECK (PriceType IN ('Original','Extension')),
    CONSTRAINT CK_PriceDetails_Time CHECK (StartDateTime < EndDateTime AND DurationMinutes > 0 AND DurationMinutes = DATEDIFF(MINUTE,StartDateTime,EndDateTime) AND DATEPART(SECOND,StartDateTime)=0 AND DATEPART(SECOND,EndDateTime)=0),
    CONSTRAINT CK_PriceDetails_Amount CHECK (PricePerHour > 0 AND Amount = ROUND(PricePerHour * DurationMinutes / 60.0,2))
);

CREATE TABLE dbo.BookingStatusHistories (
    HistoryId BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    BookingId BIGINT NOT NULL REFERENCES dbo.Bookings(BookingId),
    OldStatus VARCHAR(30) NULL,
    NewStatus VARCHAR(30) NOT NULL,
    ChangedBy INT NULL REFERENCES dbo.Users(UserId),
    Reason NVARCHAR(500) NULL,
    ChangedAt DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT CK_Histories_Old CHECK (OldStatus IS NULL OR OldStatus IN ('PendingDeposit','PendingVerification','Confirmed','CheckedIn','AwaitingPayment','Completed','Cancelled','Expired','NoShow')),
    CONSTRAINT CK_Histories_New CHECK (NewStatus IN ('PendingDeposit','PendingVerification','Confirmed','CheckedIn','AwaitingPayment','Completed','Cancelled','Expired','NoShow')),
    CONSTRAINT CK_Histories_Change CHECK (OldStatus IS NULL OR OldStatus <> NewStatus)
);

CREATE TABLE dbo.Services (
    ServiceId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    FacilityId INT NOT NULL REFERENCES dbo.Facilities(FacilityId),
    ServiceCode VARCHAR(20) NOT NULL,
    ServiceName NVARCHAR(150) NOT NULL,
    ServiceType VARCHAR(20) NOT NULL,
    Description NVARCHAR(500) NULL,
    Unit NVARCHAR(30) NOT NULL,
    UnitPrice DECIMAL(18,2) NOT NULL,
    ImageUrl NVARCHAR(500) NULL,
    IsActive BIT NOT NULL DEFAULT 1,
    CreatedAt DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAt DATETIME2(0) NULL,
    CONSTRAINT UQ_Services_Code UNIQUE (FacilityId,ServiceCode),
    CONSTRAINT UQ_Services_Facility UNIQUE (ServiceId,FacilityId),
    CONSTRAINT CK_Services_Type CHECK (ServiceType IN ('Sale','Rental')),
    CONSTRAINT CK_Services_Price CHECK (UnitPrice >= 0)
);

CREATE TABLE dbo.BookingServices (
    BookingServiceId BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    BookingId BIGINT NOT NULL,
    FacilityId INT NOT NULL,
    ServiceId INT NOT NULL,
    ServiceName NVARCHAR(150) NOT NULL,
    ServiceType VARCHAR(20) NOT NULL,
    Quantity INT NOT NULL,
    UnitPrice DECIMAL(18,2) NOT NULL,
    Amount AS (CONVERT(DECIMAL(18,2),Quantity * UnitPrice)) PERSISTED,
    ReturnedQuantity INT NOT NULL DEFAULT 0,
    Note NVARCHAR(255) NULL,
    AddedBy INT NOT NULL REFERENCES dbo.Users(UserId),
    AddedAt DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_BookingServices_BookingFacility FOREIGN KEY (BookingId,FacilityId) REFERENCES dbo.Bookings(BookingId,FacilityId),
    CONSTRAINT FK_BookingServices_ServiceFacility FOREIGN KEY (ServiceId,FacilityId) REFERENCES dbo.Services(ServiceId,FacilityId),
    CONSTRAINT CK_BookingServices_Type CHECK (ServiceType IN ('Sale','Rental')),
    CONSTRAINT CK_BookingServices_Amounts CHECK (Quantity > 0 AND UnitPrice >= 0 AND ReturnedQuantity BETWEEN 0 AND Quantity AND (ServiceType='Rental' OR ReturnedQuantity=0))
);

CREATE TABLE dbo.Payments (
    PaymentId BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    PaymentCode VARCHAR(30) NOT NULL UNIQUE,
    BookingId BIGINT NOT NULL REFERENCES dbo.Bookings(BookingId),
    PaymentType VARCHAR(20) NOT NULL,
    PaymentMethod VARCHAR(20) NOT NULL,
    Amount DECIMAL(18,2) NOT NULL,
    Status VARCHAR(20) NOT NULL DEFAULT 'Pending',
    TransactionReference VARCHAR(100) NULL,
    ProofImageUrl NVARCHAR(500) NULL,
    RelatedPaymentId BIGINT NULL,
    RecipientBankName NVARCHAR(100) NULL,
    RecipientAccountNumber VARCHAR(30) NULL,
    RecipientAccountName NVARCHAR(150) NULL,
    OccurredAt DATETIME2(0) NULL,
    CreatedBy INT NOT NULL REFERENCES dbo.Users(UserId),
    CreatedAt DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ConfirmedBy INT NULL REFERENCES dbo.Users(UserId),
    ConfirmedAt DATETIME2(0) NULL,
    Note NVARCHAR(500) NULL,
    RowVersion ROWVERSION NOT NULL,
    CONSTRAINT UQ_Payments_Booking UNIQUE (PaymentId,BookingId),
    CONSTRAINT FK_Payments_Related FOREIGN KEY (RelatedPaymentId,BookingId) REFERENCES dbo.Payments(PaymentId,BookingId),
    CONSTRAINT CK_Payments_Type CHECK ((PaymentType='Refund' AND RelatedPaymentId IS NOT NULL AND RelatedPaymentId<>PaymentId) OR (PaymentType IN ('Deposit','FinalPayment') AND RelatedPaymentId IS NULL)),
    CONSTRAINT CK_Payments_Method CHECK (PaymentMethod IN ('Cash','BankTransfer')),
    CONSTRAINT CK_Payments_Amount CHECK (Amount > 0),
    CONSTRAINT CK_Payments_Status CHECK (Status IN ('Pending','Confirmed','Rejected','Cancelled')),
    CONSTRAINT CK_Payments_Confirmation CHECK ((Status='Confirmed' AND ConfirmedBy IS NOT NULL AND ConfirmedAt IS NOT NULL AND OccurredAt IS NOT NULL AND OccurredAt <= ConfirmedAt) OR (Status<>'Confirmed' AND ConfirmedBy IS NULL AND ConfirmedAt IS NULL))
);

CREATE TABLE dbo.Complaints (
    ComplaintId BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    CustomerId INT NOT NULL REFERENCES dbo.Users(UserId),
    FacilityId INT NOT NULL REFERENCES dbo.Facilities(FacilityId),
    BookingId BIGINT NULL,
    Title NVARCHAR(200) NOT NULL,
    Description NVARCHAR(MAX) NOT NULL,
    EvidenceUrl NVARCHAR(500) NULL,
    Status VARCHAR(20) NOT NULL DEFAULT 'Pending',
    AdminResponse NVARCHAR(MAX) NULL,
    ResolvedBy INT NULL REFERENCES dbo.Users(UserId),
    CreatedAt DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ResolvedAt DATETIME2(0) NULL,
    CONSTRAINT FK_Complaints_BookingCustomerFacility FOREIGN KEY (BookingId,CustomerId,FacilityId) REFERENCES dbo.Bookings(BookingId,CustomerId,FacilityId),
    CONSTRAINT CK_Complaints_Status CHECK (Status IN ('Pending','Processing','Resolved','Rejected')),
    CONSTRAINT CK_Complaints_Resolve CHECK ((Status IN ('Resolved','Rejected') AND ResolvedBy IS NOT NULL AND ResolvedAt IS NOT NULL AND AdminResponse IS NOT NULL) OR (Status IN ('Pending','Processing') AND ResolvedBy IS NULL AND ResolvedAt IS NULL))
);

CREATE TABLE dbo.AuditLogs (
    AuditLogId BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    UserId INT NULL REFERENCES dbo.Users(UserId),
    FacilityId INT NULL REFERENCES dbo.Facilities(FacilityId),
    Action VARCHAR(100) NOT NULL,
    EntityName VARCHAR(100) NOT NULL,
    EntityId VARCHAR(50) NULL,
    OldValues NVARCHAR(MAX) NULL,
    NewValues NVARCHAR(MAX) NULL,
    CreatedAt DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT CK_AuditLogs_Old CHECK (OldValues IS NULL OR ISJSON(OldValues)=1),
    CONSTRAINT CK_AuditLogs_New CHECK (NewValues IS NULL OR ISJSON(NewValues)=1)
);

CREATE UNIQUE INDEX UX_CourtImages_Primary ON dbo.CourtImages(CourtId) WHERE IsPrimary=1;
CREATE INDEX IX_UserRoles_Role ON dbo.UserRoles(RoleId,UserId);
CREATE INDEX IX_Applications_Status ON dbo.OwnerApplications(Status,SubmittedAt);
CREATE INDEX IX_Applications_Applicant ON dbo.OwnerApplications(ApplicantId,SubmittedAt);
CREATE INDEX IX_Facilities_Owner ON dbo.Facilities(OwnerId,Status);
CREATE INDEX IX_Facilities_Location ON dbo.Facilities(Province,Ward,Status);
CREATE INDEX IX_FacilityStaffs_User ON dbo.FacilityStaffs(UserId,Status) INCLUDE (FacilityId);
CREATE INDEX IX_Courts_Facility ON dbo.Courts(FacilityId,Status);
CREATE INDEX IX_Courts_Category ON dbo.Courts(CategoryId,Status);
CREATE INDEX IX_CourtImages_Order ON dbo.CourtImages(CourtId,DisplayOrder);
CREATE INDEX IX_PricingRules_Court ON dbo.CourtPricingRules(CourtId,IsActive,RuleType,DayOfWeek,SpecialDate,EffectiveFrom);
CREATE INDEX IX_Maintenance_CourtTime ON dbo.CourtMaintenanceSchedules(CourtId,StartDateTime,EndDateTime) INCLUDE (Status);
CREATE INDEX IX_Bookings_CourtTime ON dbo.Bookings(CourtId,StartDateTime,EndDateTime) INCLUDE (Status,HoldExpiresAt);
CREATE INDEX IX_Bookings_Customer ON dbo.Bookings(CustomerId,CreatedAt);
CREATE INDEX IX_Bookings_Facility ON dbo.Bookings(FacilityId,StartDateTime) INCLUDE (Status,CourtId);
CREATE INDEX IX_Bookings_StatusExpiry ON dbo.Bookings(Status,HoldExpiresAt);
CREATE INDEX IX_PriceDetails_Booking ON dbo.BookingPriceDetails(BookingId,StartDateTime);
CREATE INDEX IX_StatusHistories_Booking ON dbo.BookingStatusHistories(BookingId,ChangedAt);
CREATE INDEX IX_Services_Facility ON dbo.Services(FacilityId,IsActive);
CREATE INDEX IX_BookingServices_Booking ON dbo.BookingServices(BookingId);
CREATE INDEX IX_Payments_Booking ON dbo.Payments(BookingId,Status) INCLUDE (PaymentType,Amount);
CREATE INDEX IX_Payments_OccurredAt ON dbo.Payments(OccurredAt,Status);
CREATE INDEX IX_Payments_Related ON dbo.Payments(RelatedPaymentId,Status);
CREATE INDEX IX_Complaints_Status ON dbo.Complaints(Status,CreatedAt);
CREATE INDEX IX_AuditLogs_Facility ON dbo.AuditLogs(FacilityId,CreatedAt);
GO
