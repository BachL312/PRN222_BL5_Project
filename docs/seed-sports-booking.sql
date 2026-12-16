-- Chạy sau khi tạo bảng cho SportsBookingDB. Chỉ dùng cho môi trường phát triển.
-- Các tài khoản @sportbooking.example dùng chung mật khẩu SportDemo!2026.
USE [SportsBookingDB];
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;

IF DB_NAME() <> N'SportsBookingDB'
    THROW 51002, N'Hãy chạy script trên SportsBookingDB.', 1;

BEGIN TRY
    BEGIN TRANSACTION;

    DECLARE @LockResult int;
    EXEC @LockResult = sys.sp_getapplock
        @Resource = 'SportsBookingDB-Demo-v1',
        @LockMode = 'Exclusive',
        @LockOwner = 'Transaction',
        @LockTimeout = 10000;

    IF @LockResult < 0
        THROW 51000, N'Không lấy được khóa để thêm dữ liệu mẫu.', 1;

    DECLARE @SeedId varchar(50) = 'SportsBookingDB-Demo-v1';

    IF EXISTS (
        SELECT 1 FROM dbo.AuditLogs
        WHERE Action = 'SeedDemoData' AND EntityName = 'Database' AND EntityId = @SeedId
    )
    BEGIN
        COMMIT TRANSACTION;
        PRINT N'Dữ liệu mẫu đã được thêm trước đó.';
        RETURN;
    END;

    -- Mốc ngày tính theo giờ Việt Nam. Các cột datetime2 lưu UTC.
    DECLARE @Now datetime2(0) = SYSUTCDATETIME();
    DECLARE @LocalDate date = CONVERT(date, DATEADD(HOUR, 7, @Now));
    DECLARE @LocalMidnightUtc datetime2(0) = DATEADD(HOUR, -7, CONVERT(datetime2(0), @LocalDate));
    DECLARE @PastDate datetime2(0) = DATEADD(DAY, -30, @LocalMidnightUtc);
    DECLARE @PasswordHash nvarchar(500) =
        N'AQAAAAIAAYagAAAAEOfBZ5sWwgwnZYzmUF/lgM7ou/WzNtPNInJDf5s2aZ10bnBh5BMd3juKRMLVKdQc9A==';

    DECLARE @DemoUsers table (
        Email nvarchar(254) COLLATE Latin1_General_100_CI_AS PRIMARY KEY,
        FullName nvarchar(100),
        PhoneNumber varchar(15),
        RoleName varchar(30)
    );

    INSERT INTO @DemoUsers (Email, FullName, PhoneNumber, RoleName)
    VALUES
        (N'admin@sportbooking.example',     N'Nguyễn Minh An',  '0900000101', 'Admin'),
        (N'owner1@sportbooking.example',    N'Trần Hoàng Nam',  '0900000102', 'Owner'),
        (N'owner2@sportbooking.example',    N'Lê Ngọc Mai',     '0900000103', 'Owner'),
        (N'staff@sportbooking.example',     N'Phạm Gia Huy',    '0900000104', 'Staff'),
        (N'customer1@sportbooking.example', N'Võ Thảo Linh',    '0900000105', 'Customer'),
        (N'customer2@sportbooking.example', N'Đỗ Tuấn Kiệt',    '0900000106', 'Customer'),
        (N'applicant@sportbooking.example', N'Bùi Thu Hà',      '0900000107', 'Customer');

    IF EXISTS (SELECT 1 FROM dbo.Users AS u JOIN @DemoUsers AS d ON d.Email = u.Email)
        THROW 51001, N'Email mẫu đã có trong Users. Hãy dùng cơ sở dữ liệu phát triển khác hoặc đổi email mẫu trong script.', 1;

    INSERT INTO dbo.Roles (RoleName, Description)
    SELECT v.RoleName, v.Description
    FROM (VALUES
        ('Admin', N'Quản trị hệ thống'),
        ('Owner', N'Chủ cơ sở thể thao'),
        ('Staff', N'Nhân viên cơ sở'),
        ('Customer', N'Khách đặt sân')
    ) AS v(RoleName, Description)
    WHERE NOT EXISTS (SELECT 1 FROM dbo.Roles AS r WHERE r.RoleName = v.RoleName);

    INSERT INTO dbo.Users (FullName, Email, PasswordHash, PhoneNumber, CreatedAt)
    SELECT FullName, Email, @PasswordHash, PhoneNumber, @PastDate
    FROM @DemoUsers;

    DECLARE @Admin int = (SELECT UserId FROM dbo.Users WHERE Email = N'admin@sportbooking.example');
    DECLARE @Owner1 int = (SELECT UserId FROM dbo.Users WHERE Email = N'owner1@sportbooking.example');
    DECLARE @Owner2 int = (SELECT UserId FROM dbo.Users WHERE Email = N'owner2@sportbooking.example');
    DECLARE @Staff int = (SELECT UserId FROM dbo.Users WHERE Email = N'staff@sportbooking.example');
    DECLARE @Customer1 int = (SELECT UserId FROM dbo.Users WHERE Email = N'customer1@sportbooking.example');
    DECLARE @Customer2 int = (SELECT UserId FROM dbo.Users WHERE Email = N'customer2@sportbooking.example');
    DECLARE @Applicant int = (SELECT UserId FROM dbo.Users WHERE Email = N'applicant@sportbooking.example');

    INSERT INTO dbo.UserRoles (UserId, RoleId, AssignedAt)
    SELECT u.UserId, r.RoleId, @PastDate
    FROM @DemoUsers AS d
    JOIN dbo.Users AS u ON u.Email = d.Email
    JOIN dbo.Roles AS r ON r.RoleName = d.RoleName;

    INSERT INTO dbo.OwnerApplications (
        ApplicantId, FacilityName, Address, Province, Ward, ContactPhone, ContactEmail,
        Description, Status, SubmittedAt, ReviewedBy, ReviewedAt
    )
    SELECT u.UserId, v.FacilityName, v.Address, N'Thành phố Hồ Chí Minh', v.Ward,
           u.PhoneNumber, u.Email, v.Description, v.Status, v.SubmittedAt, v.ReviewedBy, v.ReviewedAt
    FROM (VALUES
        (@Owner1, N'Nhà thi đấu Bình Minh', N'12 đường Nguyễn Gia Trí', N'Thạnh Mỹ Tây',
         N'Sân cầu lông và pickleball trong nhà.', 'Approved', DATEADD(DAY, 1, @PastDate), @Admin, DATEADD(DAY, 2, @PastDate)),
        (@Owner2, N'Sân bóng Sông Xanh', N'25 đường Tô Ngọc Vân', N'Tam Bình',
         N'Sân bóng mini cỏ nhân tạo.', 'Approved', DATEADD(DAY, 1, @PastDate), @Admin, DATEADD(DAY, 2, @PastDate)),
        (@Applicant, N'Câu lạc bộ Thể thao Mây Trắng', N'40 đường Nguyễn Oanh', N'An Nhơn',
         N'Hồ sơ đăng ký cơ sở mới đang chờ duyệt.', 'Pending', @Now, NULL, NULL)
    ) AS v(UserId, FacilityName, Address, Ward, Description, Status, SubmittedAt, ReviewedBy, ReviewedAt)
    JOIN dbo.Users AS u ON u.UserId = v.UserId;

    INSERT INTO dbo.Facilities (
        OwnerId, ApplicationId, FacilityCode, FacilityName, Description, Address, Province,
        Ward, PhoneNumber, Email, Status, CoverImageUrl, BankName, BankAccountNumber,
        BankAccountName, CreatedAt
    )
    SELECT a.ApplicantId, a.ApplicationId, v.FacilityCode, a.FacilityName, a.Description,
           a.Address, a.Province, a.Ward, a.ContactPhone, a.ContactEmail, 'Active',
           v.CoverImageUrl, N'Ngân hàng Demo', v.BankAccountNumber, u.FullName, a.ReviewedAt
    FROM dbo.OwnerApplications AS a
    JOIN dbo.Users AS u ON u.UserId = a.ApplicantId
    JOIN (VALUES
        (@Owner1, 'DEMO-FAC-01', '0000000001', N'https://placehold.co/960x540/png?text=Binh+Minh'),
        (@Owner2, 'DEMO-FAC-02', '0000000002', N'https://placehold.co/960x540/png?text=Song+Xanh')
    ) AS v(OwnerId, FacilityCode, BankAccountNumber, CoverImageUrl) ON v.OwnerId = a.ApplicantId
    WHERE a.Status = 'Approved';

    DECLARE @Facility1 int = (SELECT FacilityId FROM dbo.Facilities WHERE FacilityCode = 'DEMO-FAC-01');
    DECLARE @Facility2 int = (SELECT FacilityId FROM dbo.Facilities WHERE FacilityCode = 'DEMO-FAC-02');
    DECLARE @FacilityCreatedAt datetime2(0) = DATEADD(DAY, 2, @PastDate);

    INSERT INTO dbo.FacilityStaffs (FacilityId, UserId, EmployeeCode, Position, Status, JoinedAt, CreatedBy)
    VALUES
        (@Facility1, @Staff, 'DEMO-NV01', N'Lễ tân', 'Active', DATEADD(DAY, 1, @FacilityCreatedAt), @Owner1),
        (@Facility2, @Staff, 'DEMO-NV01', N'Hỗ trợ vận hành', 'Suspended', DATEADD(DAY, 1, @FacilityCreatedAt), @Owner2);

    INSERT INTO dbo.FacilityPolicies (FacilityId, UpdatedAt)
    VALUES (@Facility1, @FacilityCreatedAt), (@Facility2, @FacilityCreatedAt);

    INSERT INTO dbo.SportCategories (CategoryName, Description, CreatedAt)
    SELECT v.CategoryName, v.Description, @FacilityCreatedAt
    FROM (VALUES
        (N'Cầu lông', N'Sân thi đấu cầu lông'),
        (N'Pickleball', N'Sân thi đấu pickleball'),
        (N'Bóng đá', N'Sân bóng đá mini')
    ) AS v(CategoryName, Description)
    WHERE NOT EXISTS (SELECT 1 FROM dbo.SportCategories AS s WHERE s.CategoryName = v.CategoryName);

    INSERT INTO dbo.Courts (
        FacilityId, CategoryId, CourtCode, CourtName, CourtSize, SurfaceType,
        IsIndoor, Capacity, BasePrice, Status, CreatedAt
    )
    SELECT v.FacilityId, c.CategoryId, v.CourtCode, v.CourtName, v.CourtSize, v.SurfaceType,
           v.IsIndoor, v.Capacity, v.BasePrice, v.Status, @FacilityCreatedAt
    FROM (VALUES
        (@Facility1, N'Cầu lông',   'CL-01', N'Sân cầu lông 1', N'13,4 × 6,1 m', N'Thảm PVC', 1, 4, 130000, 'Active'),
        (@Facility1, N'Pickleball', 'PB-01', N'Sân pickleball 1', N'13,4 × 6,1 m', N'Acrylic', 1, 4, 160000, 'Active'),
        (@Facility2, N'Bóng đá',    'BD-01', N'Sân bóng đá 5 người', N'40 × 20 m', N'Cỏ nhân tạo', 0, 10, 300000, 'Active'),
        (@Facility2, N'Bóng đá',    'BD-02', N'Sân bóng đá 7 người', N'60 × 35 m', N'Cỏ nhân tạo', 0, 14, 450000, 'Maintenance')
    ) AS v(FacilityId, CategoryName, CourtCode, CourtName, CourtSize, SurfaceType, IsIndoor, Capacity, BasePrice, Status)
    JOIN dbo.SportCategories AS c ON c.CategoryName = v.CategoryName;

    DECLARE @Badminton int = (SELECT CourtId FROM dbo.Courts WHERE FacilityId = @Facility1 AND CourtCode = 'CL-01');
    DECLARE @Pickleball int = (SELECT CourtId FROM dbo.Courts WHERE FacilityId = @Facility1 AND CourtCode = 'PB-01');
    DECLARE @Football int = (SELECT CourtId FROM dbo.Courts WHERE FacilityId = @Facility2 AND CourtCode = 'BD-01');
    DECLARE @FootballMaintenance int = (SELECT CourtId FROM dbo.Courts WHERE FacilityId = @Facility2 AND CourtCode = 'BD-02');

    -- URL ảnh minh họa có thể thay bằng URL ảnh sân của dự án.
    INSERT INTO dbo.CourtImages (CourtId, ImageUrl, IsPrimary, DisplayOrder, UploadedAt)
    VALUES
        (@Badminton, N'https://placehold.co/960x540/png?text=Badminton+1', 1, 0, @FacilityCreatedAt),
        (@Badminton, N'https://placehold.co/960x540/png?text=Badminton+Side+View', 0, 1, @FacilityCreatedAt),
        (@Pickleball, N'https://placehold.co/960x540/png?text=Pickleball+1', 1, 0, @FacilityCreatedAt),
        (@Football, N'https://placehold.co/960x540/png?text=Football+5v5', 1, 0, @FacilityCreatedAt),
        (@FootballMaintenance, N'https://placehold.co/960x540/png?text=Football+7v7', 1, 0, @FacilityCreatedAt);

    DECLARE @PromoDate date = DATEADD(DAY, -3, @LocalDate);
    INSERT INTO dbo.CourtPricingRules (
        CourtId, RuleName, RuleType, DayOfWeek, SpecialDate, StartTime, EndTime,
        PricePerHour, EffectiveFrom, EffectiveTo, CreatedAt
    )
    VALUES
        (@Badminton, N'Ưu đãi ngày khai trương', 'SpecialDate', NULL, @PromoDate,
         '08:00', '11:00', 120000, @PromoDate, @PromoDate, @FacilityCreatedAt),
        (@Badminton, N'Tối thứ Bảy', 'Weekly', 6, NULL, '18:00', '22:00', 180000, @LocalDate, NULL, @FacilityCreatedAt),
        (@Football, N'Tối Chủ nhật', 'Weekly', 0, NULL, '18:00', '22:00', 380000, @LocalDate, NULL, @FacilityCreatedAt);

    DECLARE @PromoRule int = (
        SELECT PricingRuleId FROM dbo.CourtPricingRules
        WHERE CourtId = @Badminton AND RuleType = 'SpecialDate' AND SpecialDate = @PromoDate
    );

    DECLARE @MaintenanceDayUtc datetime2(0) = DATEADD(DAY, 2, @LocalMidnightUtc);
    INSERT INTO dbo.CourtMaintenanceSchedules (CourtId, StartDateTime, EndDateTime, Reason, CreatedBy, CreatedAt)
    VALUES
        (@FootballMaintenance, DATEADD(HOUR, 8, @MaintenanceDayUtc), DATEADD(HOUR, 12, @MaintenanceDayUtc), N'Thay cỏ khu vực cầu môn.', @Owner2, @Now),
        (@Badminton, DATEADD(HOUR, 13, @MaintenanceDayUtc), DATEADD(HOUR, 15, @MaintenanceDayUtc), N'Vệ sinh thảm sân.', @Owner1, @Now);

    INSERT INTO dbo.Services (
        FacilityId, ServiceCode, ServiceName, ServiceType, Unit, UnitPrice, CreatedAt
    )
    VALUES
        (@Facility1, 'NUOC', N'Nước suối 500 ml', 'Sale', N'Chai', 10000, @FacilityCreatedAt),
        (@Facility1, 'VOT-CL', N'Thuê vợt cầu lông', 'Rental', N'Cây', 30000, @FacilityCreatedAt),
        (@Facility2, 'NUOC', N'Nước suối 500 ml', 'Sale', N'Chai', 10000, @FacilityCreatedAt),
        (@Facility2, 'BONG', N'Thuê bóng đá', 'Rental', N'Quả', 40000, @FacilityCreatedAt);

    DECLARE @BookingSeed table (
        BookingCode varchar(30) PRIMARY KEY,
        CourtId int,
        CustomerId int NULL,
        BookingSource varchar(20),
        DayOffset int,
        StartHour int,
        DurationMinutes int,
        PricePerHour decimal(18,2),
        PricingRuleId int NULL,
        Status varchar(30),
        CreatedBy int,
        CreatedAt datetime2(0)
    );

    INSERT INTO @BookingSeed
    VALUES
        ('DEMO-BK-001', @Badminton, @Customer1, 'Online', -3,  9, 60, 120000, @PromoRule, 'Completed', @Customer1, DATEADD(DAY, -5, @LocalMidnightUtc)),
        ('DEMO-BK-002', @Football,  @Customer2, 'Online',  1, 16, 90, 300000, NULL, 'Confirmed', @Customer2, DATEADD(HOUR, -2, @Now)),
        ('DEMO-BK-003', @Pickleball,@Customer1, 'Online',  2, 15, 60, 160000, NULL, 'PendingDeposit', @Customer1, @Now),
        ('DEMO-BK-004', @Badminton, @Customer2, 'Online',  3, 10, 60, 130000, NULL, 'PendingVerification', @Customer2, DATEADD(MINUTE, -5, @Now)),
        ('DEMO-BK-005', @Football,  @Customer1, 'Online',  4, 10, 60, 300000, NULL, 'Cancelled', @Customer1, DATEADD(HOUR, -3, @Now)),
        ('DEMO-BK-006', @Football,  NULL,       'WalkIn', -1, 17, 60, 300000, NULL, 'AwaitingPayment', @Owner2, DATEADD(MINUTE, -425, @LocalMidnightUtc));

    INSERT INTO dbo.Bookings (
        BookingCode, FacilityId, CourtId, CustomerId, CustomerName, CustomerPhone, BookingSource,
        StartDateTime, EndDateTime, ActualCheckIn, ActualCheckOut, CourtAmount, ServiceAmount,
        DepositPercent, DepositRequired, PolicySnapshot, Status, HoldExpiresAt, CancelReason,
        CancelledAt, CancelledBy, CreatedBy, CreatedAt
    )
    SELECT s.BookingCode, c.FacilityId, c.CourtId, s.CustomerId,
           COALESCE(u.FullName, N'Khách vãng lai'), COALESCE(u.PhoneNumber, '0900000199'), s.BookingSource,
           t.StartAt, t.EndAt,
           CASE WHEN s.Status IN ('Completed', 'AwaitingPayment') THEN t.StartAt END,
           CASE WHEN s.Status IN ('Completed', 'AwaitingPayment') THEN t.EndAt END,
           price.CourtAmount, CASE WHEN s.BookingCode = 'DEMO-BK-001' THEN 50000 ELSE 0 END,
           p.DepositPercent, ROUND(price.CourtAmount * p.DepositPercent / 100.0, 2),
           (
               SELECT p.DepositPercent, p.MinBookingMinutes, p.MaxBookingMinutes, p.SlotMinutes,
                      p.MaxAdvanceDays, p.HoldMinutes, p.VerificationMinutes, p.FreeCancelHours,
                      p.PartialCancelHours, p.PartialRefundPercent, p.NoShowMinutes, p.EarlyCheckInMinutes
               FOR JSON PATH, WITHOUT_ARRAY_WRAPPER
           ),
           s.Status,
           CASE s.Status
               WHEN 'PendingDeposit' THEN DATEADD(MINUTE, p.HoldMinutes, s.CreatedAt)
               WHEN 'PendingVerification' THEN DATEADD(MINUTE, p.VerificationMinutes + 2, s.CreatedAt)
           END,
           CASE WHEN s.Status = 'Cancelled' THEN N'Khách đổi lịch trước hạn hủy miễn phí.' END,
           CASE WHEN s.Status = 'Cancelled' THEN DATEADD(HOUR, -1, @Now) END,
           CASE WHEN s.Status = 'Cancelled' THEN s.CustomerId END,
           s.CreatedBy, s.CreatedAt
    FROM @BookingSeed AS s
    JOIN dbo.Courts AS c ON c.CourtId = s.CourtId
    JOIN dbo.FacilityPolicies AS p ON p.FacilityId = c.FacilityId
    LEFT JOIN dbo.Users AS u ON u.UserId = s.CustomerId
    CROSS APPLY (VALUES (DATEADD(HOUR, s.StartHour, DATEADD(DAY, s.DayOffset, @LocalMidnightUtc)))) AS starts(StartAt)
    CROSS APPLY (VALUES (starts.StartAt, DATEADD(MINUTE, s.DurationMinutes, starts.StartAt))) AS t(StartAt, EndAt)
    CROSS APPLY (VALUES (ROUND(s.PricePerHour * s.DurationMinutes / 60.0, 2))) AS price(CourtAmount);

    INSERT INTO dbo.BookingPriceDetails (
        BookingId, CourtId, PricingRuleId, StartDateTime, EndDateTime, DurationMinutes,
        PricePerHour, Amount, CreatedAt
    )
    SELECT b.BookingId, b.CourtId, s.PricingRuleId, b.StartDateTime, b.EndDateTime,
           s.DurationMinutes, s.PricePerHour, b.CourtAmount, b.CreatedAt
    FROM @BookingSeed AS s
    JOIN dbo.Bookings AS b ON b.BookingCode = s.BookingCode;

    INSERT INTO dbo.BookingServices (
        BookingId, FacilityId, ServiceId, ServiceName, ServiceType, Quantity,
        UnitPrice, ReturnedQuantity, AddedBy, AddedAt
    )
    SELECT b.BookingId, b.FacilityId, s.ServiceId, s.ServiceName, s.ServiceType, v.Quantity,
           s.UnitPrice, v.ReturnedQuantity, @Staff, b.ActualCheckIn
    FROM dbo.Bookings AS b
    CROSS JOIN (VALUES ('NUOC', 2, 0), ('VOT-CL', 1, 1)) AS v(ServiceCode, Quantity, ReturnedQuantity)
    JOIN dbo.Services AS s ON s.FacilityId = b.FacilityId AND s.ServiceCode = v.ServiceCode
    WHERE b.BookingCode = 'DEMO-BK-001';

    INSERT INTO dbo.Payments (
        PaymentCode, BookingId, PaymentType, PaymentMethod, Amount, Status,
        TransactionReference, OccurredAt, CreatedBy, CreatedAt, ConfirmedBy, ConfirmedAt
    )
    SELECT CONCAT(b.BookingCode, '-D'), b.BookingId, 'Deposit', v.PaymentMethod,
           b.DepositRequired, v.Status,
           CASE WHEN v.PaymentMethod = 'BankTransfer' THEN CONCAT('TX-', b.BookingCode) END,
           v.PaidAt, b.CreatedBy, v.PaidAt, v.ConfirmedBy,
           CASE WHEN v.ConfirmedBy IS NOT NULL THEN DATEADD(MINUTE, 1, v.PaidAt) END
    FROM @BookingSeed AS s
    JOIN dbo.Bookings AS b ON b.BookingCode = s.BookingCode
    CROSS APPLY (VALUES (
        CASE WHEN b.BookingSource = 'WalkIn' THEN 'Cash' ELSE 'BankTransfer' END,
        CASE WHEN b.Status = 'PendingVerification' THEN 'Pending' ELSE 'Confirmed' END,
        DATEADD(MINUTE, 2, b.CreatedAt),
        CASE b.FacilityId WHEN @Facility1 THEN @Staff ELSE @Owner2 END
    )) AS payment(PaymentMethod, Status, PaidAt, OperatorId)
    CROSS APPLY (VALUES (
        payment.PaymentMethod, payment.Status, payment.PaidAt,
        CASE WHEN payment.Status = 'Confirmed' THEN payment.OperatorId END
    )) AS v(PaymentMethod, Status, PaidAt, ConfirmedBy)
    WHERE b.Status <> 'PendingDeposit';

    INSERT INTO dbo.Payments (
        PaymentCode, BookingId, PaymentType, PaymentMethod, Amount, Status,
        OccurredAt, CreatedBy, CreatedAt, ConfirmedBy, ConfirmedAt
    )
    SELECT 'DEMO-BK-001-F', b.BookingId, 'FinalPayment', 'Cash',
           b.CourtAmount + b.ServiceAmount - b.DepositRequired, 'Confirmed',
           b.ActualCheckOut, @Staff, b.ActualCheckOut, @Staff, DATEADD(MINUTE, 1, b.ActualCheckOut)
    FROM dbo.Bookings AS b
    WHERE b.BookingCode = 'DEMO-BK-001';

    INSERT INTO dbo.Payments (
        PaymentCode, BookingId, PaymentType, PaymentMethod, Amount, Status, RelatedPaymentId,
        OccurredAt, CreatedBy, CreatedAt, ConfirmedBy, ConfirmedAt
    )
    SELECT 'DEMO-BK-005-R', b.BookingId, 'Refund', 'BankTransfer', d.Amount, 'Confirmed', d.PaymentId,
           b.CancelledAt, @Owner2, b.CancelledAt, @Owner2, DATEADD(MINUTE, 1, b.CancelledAt)
    FROM dbo.Bookings AS b
    JOIN dbo.Payments AS d ON d.BookingId = b.BookingId AND d.PaymentCode = 'DEMO-BK-005-D'
    WHERE b.BookingCode = 'DEMO-BK-005';

    INSERT INTO dbo.BookingStatusHistories (BookingId, OldStatus, NewStatus, ChangedBy, ChangedAt)
    SELECT b.BookingId, h.OldStatus, h.NewStatus, h.ChangedBy, h.ChangedAt
    FROM @BookingSeed AS s
    JOIN dbo.Bookings AS b ON b.BookingCode = s.BookingCode
    LEFT JOIN dbo.Payments AS d ON d.PaymentCode = CONCAT(b.BookingCode, '-D')
    CROSS APPLY (VALUES
        (CAST(NULL AS varchar(30)), 'PendingDeposit', b.CreatedBy, b.CreatedAt),
        ('PendingDeposit', 'PendingVerification', b.CreatedBy, CASE WHEN b.BookingSource = 'Online' THEN d.OccurredAt END),
        (CASE WHEN b.BookingSource = 'Online' THEN 'PendingVerification' ELSE 'PendingDeposit' END,
            'Confirmed', d.ConfirmedBy, d.ConfirmedAt),
        ('Confirmed', 'CheckedIn', d.ConfirmedBy, b.ActualCheckIn),
        ('CheckedIn', 'AwaitingPayment', d.ConfirmedBy, b.ActualCheckOut),
        ('AwaitingPayment', 'Completed', d.ConfirmedBy, CASE WHEN b.Status = 'Completed' THEN DATEADD(MINUTE, 1, b.ActualCheckOut) END),
        ('Confirmed', 'Cancelled', b.CancelledBy, b.CancelledAt)
    ) AS h(OldStatus, NewStatus, ChangedBy, ChangedAt)
    WHERE h.ChangedAt IS NOT NULL;

    INSERT INTO dbo.Complaints (CustomerId, FacilityId, BookingId, Title, Description, CreatedAt)
    SELECT b.CustomerId, b.FacilityId, b.BookingId, N'Góp ý về quạt thông gió',
           N'Khu vực sân cầu lông khá nóng trong giờ chơi. Mong cơ sở kiểm tra quạt thông gió.',
           DATEADD(HOUR, 1, b.ActualCheckOut)
    FROM dbo.Bookings AS b
    WHERE b.BookingCode = 'DEMO-BK-001';

    INSERT INTO dbo.AuditLogs (UserId, FacilityId, Action, EntityName, EntityId, NewValues, CreatedAt)
    VALUES
        (@Owner1, @Facility1, 'Activate', 'Facility', CONVERT(varchar(50), @Facility1), N'{"Status":"Active"}', @FacilityCreatedAt),
        (@Admin, NULL, 'SeedDemoData', 'Database', @SeedId, N'{"Version":1}', @Now);

    COMMIT TRANSACTION;
    PRINT N'Đã thêm dữ liệu mẫu cho SportsBookingDB.';
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
