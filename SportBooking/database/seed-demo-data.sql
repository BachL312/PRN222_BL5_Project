-- Chạy sau schema.sql hoặc --initialize. Có thể chạy cùng bộ mẫu nhỏ trước đây.
-- Tài khoản @bulk.sportbooking.example sử dụng mật khẩu SportDemo!2026.
-- Đăng nhập thử bằng admin, owner001, staff001 hoặc customer001 cùng miền email trên.
-- Các đơn chờ cọc và chờ xác minh tự hết hạn theo chính sách của cơ sở.
-- Dữ liệu dành cho môi trường phát triển và kiểm thử.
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
    THROW 51020, N'Hãy chạy script trên SportsBookingDB.', 1;

BEGIN TRY
    BEGIN TRANSACTION;

    DECLARE @SeedId varchar(50) = 'SportsBooking-BulkDemo-v1';
    DECLARE @LockResult int;
    EXEC @LockResult = sys.sp_getapplock
        @Resource = @SeedId, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;
    IF @LockResult < 0
        THROW 51021, N'Không lấy được khóa để nạp dữ liệu mẫu.', 1;

    IF EXISTS (
        SELECT 1 FROM dbo.AuditLogs
        WHERE Action = 'SeedDemoData' AND EntityName = 'Database' AND EntityId = @SeedId
    )
    BEGIN
        COMMIT TRANSACTION;
        PRINT N'Bộ dữ liệu mẫu mở rộng đã được nạp.';
        RETURN;
    END;

    IF EXISTS (SELECT 1 FROM dbo.Users WHERE Email LIKE N'%@bulk.sportbooking.example')
        THROW 51022, N'Miền email bulk.sportbooking.example đã được sử dụng.', 1;

    DECLARE @Now datetime2(0) = SYSUTCDATETIME();
    DECLARE @Today date = CONVERT(date, DATEADD(HOUR, 7, @Now));
    DECLARE @LocalHour int = DATEPART(HOUR, DATEADD(HOUR, 7, @Now));
    DECLARE @TodayUtc datetime2(0) = DATEADD(HOUR, -7, CONVERT(datetime2(0), @Today));
    DECLARE @BaseDate datetime2(0) = DATEADD(DAY, -120, @TodayUtc);
    DECLARE @PasswordHash nvarchar(500) =
        N'AQAAAAIAAYagAAAAEOfBZ5sWwgwnZYzmUF/lgM7ou/WzNtPNInJDf5s2aZ10bnBh5BMd3juKRMLVKdQc9A==';
    DECLARE @Numbers table (Number int PRIMARY KEY);
    INSERT INTO @Numbers (Number)
    SELECT TOP (120) 1 + a.Digit + 10 * b.Digit + 100 * c.Digit
    FROM (VALUES (0),(1),(2),(3),(4),(5),(6),(7),(8),(9)) AS a(Digit)
    CROSS JOIN (VALUES (0),(1),(2),(3),(4),(5),(6),(7),(8),(9)) AS b(Digit)
    CROSS JOIN (VALUES (0),(1)) AS c(Digit)
    ORDER BY 1;

    INSERT INTO dbo.Roles (RoleName, Description)
    SELECT v.RoleName, v.Description
    FROM (VALUES ('Admin', N'Quản trị hệ thống'), ('Owner', N'Chủ cơ sở'),
                 ('Staff', N'Nhân viên'), ('Customer', N'Khách đặt sân')) AS v(RoleName, Description)
    WHERE NOT EXISTS (SELECT 1 FROM dbo.Roles AS r WHERE r.RoleName = v.RoleName);

    DECLARE @Accounts table (
        RoleName varchar(30), AccountNo int, UserId int NULL,
        Email nvarchar(254) COLLATE Latin1_General_100_CI_AS, FullName nvarchar(100),
        PhoneNumber varchar(15), Status varchar(20),
        PRIMARY KEY (RoleName, AccountNo)
    );

    INSERT INTO @Accounts (RoleName, AccountNo, Email, FullName, PhoneNumber, Status)
    SELECT role.RoleName, n.Number,
           CONCAT(role.EmailPrefix, CASE WHEN role.RoleName = 'Admin' THEN '' ELSE RIGHT(CONCAT('00', n.Number), 3) END,
                  '@bulk.sportbooking.example'),
           CONCAT(names.FamilyName, N' ', names.GivenName, CASE WHEN n.Number > 12 THEN CONCAT(N' ', n.Number) ELSE N'' END),
           CONCAT('0901', role.PhoneGroup, RIGHT(CONCAT('000', n.Number), 4)),
           CASE WHEN role.RoleName = 'Customer' AND n.Number > 117 THEN 'Inactive'
                WHEN role.RoleName = 'Customer' AND n.Number > 114 THEN 'Locked' ELSE 'Active' END
    FROM (VALUES ('Admin','admin','01',1), ('Owner','owner','02',6), ('Staff','staff','03',12),
                 ('Customer','customer','04',120)) AS role(RoleName, EmailPrefix, PhoneGroup, AccountCount)
    JOIN @Numbers AS n ON n.Number <= role.AccountCount
    JOIN (VALUES (1,N'Nguyễn',N'Gia An'), (2,N'Trần',N'Minh Khang'), (3,N'Lê',N'Ngọc Lan'),
                 (4,N'Phạm',N'Thanh Huy'), (5,N'Võ',N'Thảo Vy'), (6,N'Đỗ',N'Tuấn Kiệt'),
                 (7,N'Bùi',N'Thu Hà'), (8,N'Phan',N'Quốc Bảo'), (9,N'Hồ',N'Trúc Mai'),
                 (10,N'Vũ',N'Hải Nam'), (11,N'Đặng',N'Khánh Ly'), (12,N'Ngô',N'Anh Dũng'))
        AS names(NameNo, FamilyName, GivenName) ON names.NameNo = (n.Number - 1 + CONVERT(int, role.PhoneGroup)) % 12 + 1;

    INSERT INTO dbo.Users (FullName, Email, PasswordHash, PhoneNumber, Status, CreatedAt)
    SELECT FullName, Email, @PasswordHash, PhoneNumber, Status, @BaseDate FROM @Accounts;

    UPDATE a SET UserId = u.UserId
    FROM @Accounts AS a JOIN dbo.Users AS u ON u.Email = a.Email;

    DECLARE @AdminId int = (SELECT UserId FROM @Accounts WHERE RoleName = 'Admin');

    INSERT INTO dbo.UserRoles (UserId, RoleId, AssignedAt)
    SELECT a.UserId, r.RoleId, @BaseDate
    FROM @Accounts AS a JOIN dbo.Roles AS r
        ON r.RoleName = a.RoleName OR (a.RoleName IN ('Owner','Admin') AND r.RoleName = 'Customer');

    DECLARE @Facilities table (
        FacilityNo int PRIMARY KEY, FacilityCode varchar(20), FacilityId int NULL,
        FacilityName nvarchar(150), Address nvarchar(300), Province nvarchar(100), Ward nvarchar(100),
        Status varchar(20), OwnerId int NULL
    );
    INSERT INTO @Facilities (FacilityNo, FacilityCode, FacilityName, Address, Province, Ward, Status)
    SELECT v.FacilityNo, CONCAT('DEMO-BULK-', RIGHT(CONCAT('0', v.FacilityNo), 2)), v.FacilityName,
           v.Address, v.Province, v.Ward, v.Status
    FROM (VALUES
        (1,N'Thể thao Bình An',N'18 đường Trần Não',N'TP. Hồ Chí Minh',N'An Khánh','Active'),
        (2,N'Nhà thi đấu Bờ Đông',N'54 đường Phạm Văn Đồng',N'TP. Hồ Chí Minh',N'Hiệp Bình','Active'),
        (3,N'Sân thể thao Vườn Cau',N'36 đường Nguyễn Oanh',N'TP. Hồ Chí Minh',N'An Nhơn','Active'),
        (4,N'Cụm sân Hồ Tây',N'22 đường Lạc Long Quân',N'Hà Nội',N'Tây Hồ','Active'),
        (5,N'Thể thao Sông Nhuệ',N'15 đường Nguyễn Trãi',N'Hà Nội',N'Thanh Xuân','Active'),
        (6,N'Trung tâm Hòa Xuân',N'30 đường Nguyễn Phước Lan',N'Đà Nẵng',N'Hòa Xuân','Active'),
        (7,N'Sân thể thao An Hải',N'41 đường Ngô Quyền',N'Đà Nẵng',N'An Hải','Active'),
        (8,N'Trung tâm Cồn Khương',N'32 đường Cách Mạng Tháng Tám',N'Cần Thơ',N'Ninh Kiều','Active'),
        (9,N'Cụm sân Tây Đô',N'26 đường Mậu Thân',N'Cần Thơ',N'An Bình','Active'),
        (10,N'Nhà thi đấu Hoa Sứ',N'61 đường Điện Biên Phủ',N'Đà Nẵng',N'Thanh Khê','Approved'),
        (11,N'Thể thao Phú An',N'17 đường Lê Văn Khương',N'TP. Hồ Chí Minh',N'Thới An','Inactive'),
        (12,N'Sân thể thao Vòm Xanh',N'50 đường Tây Sơn',N'Hà Nội',N'Đống Đa','Suspended')
    ) AS v(FacilityNo, FacilityName, Address, Province, Ward, Status);

    UPDATE f SET OwnerId = a.UserId
    FROM @Facilities AS f JOIN @Accounts AS a ON a.RoleName = 'Owner' AND a.AccountNo = (f.FacilityNo + 1) / 2;

    INSERT INTO dbo.OwnerApplications (
        ApplicantId, FacilityName, Address, Province, Ward, ContactPhone, ContactEmail, Description,
        VerificationDocumentUrl, Status, SubmittedAt, ReviewedBy, ReviewedAt
    )
    SELECT f.OwnerId, f.FacilityName, f.Address, f.Province, f.Ward, a.PhoneNumber, a.Email,
           N'Cơ sở có sân tập, khu vực nghỉ và dịch vụ cho thuê dụng cụ.',
           N'https://placehold.co/800x600/png?text=Ho+so+mau', 'Approved',
           DATEADD(DAY, 1, @BaseDate), @AdminId, DATEADD(DAY, 3, @BaseDate)
    FROM @Facilities AS f JOIN @Accounts AS a ON a.UserId = f.OwnerId;

    INSERT INTO dbo.OwnerApplications (
        ApplicantId, FacilityName, Address, Province, Ward, ContactPhone, ContactEmail, Description,
        VerificationDocumentUrl, Status, SubmittedAt, ReviewedBy, ReviewedAt, RejectionReason
    )
    SELECT a.UserId, CONCAT(N'Hồ sơ cơ sở thể thao ', a.AccountNo), f.Address, f.Province, f.Ward,
           a.PhoneNumber, a.Email, N'Đăng ký mở cơ sở thể thao cộng đồng.',
           N'https://placehold.co/800x600/png?text=Ho+so+mau',
           CASE WHEN a.AccountNo % 2 = 0 THEN 'Rejected' ELSE 'Pending' END,
           DATEADD(DAY, 100 - a.AccountNo, @TodayUtc),
           CASE WHEN a.AccountNo % 2 = 0 THEN @AdminId END,
           CASE WHEN a.AccountNo % 2 = 0 THEN DATEADD(DAY, 101 - a.AccountNo, @TodayUtc) END,
           CASE WHEN a.AccountNo % 2 = 0 THEN N'Cần bổ sung giấy tờ chứng minh quyền sử dụng địa điểm.' END
    FROM @Accounts AS a
    JOIN @Facilities AS f ON f.FacilityNo = a.AccountNo - 100
    WHERE a.RoleName = 'Customer' AND a.AccountNo BETWEEN 101 AND 112;

    INSERT INTO dbo.Facilities (
        OwnerId, ApplicationId, FacilityCode, FacilityName, Description, Address, Province, Ward, PhoneNumber, Email,
        OpeningTime, ClosingTime, CoverImageUrl, BankName, BankAccountNumber, BankAccountName, Status, SuspensionReason, CreatedAt
    )
    SELECT f.OwnerId, a.ApplicationId, f.FacilityCode, f.FacilityName, a.Description, f.Address, f.Province, f.Ward,
           a.ContactPhone, a.ContactEmail, '06:00', '22:00',
           CONCAT(N'https://placehold.co/960x540/png?text=', f.FacilityCode),
           N'Ngân hàng Demo', CONCAT('00000000', RIGHT(CONCAT('0', f.FacilityNo), 2)), u.FullName, f.Status,
           CASE WHEN f.Status = 'Suspended' THEN N'Tạm dừng để rà soát hồ sơ cơ sở.' END, a.ReviewedAt
    FROM @Facilities AS f
    JOIN dbo.OwnerApplications AS a ON a.ApplicantId = f.OwnerId AND a.FacilityName = f.FacilityName
    JOIN dbo.Users AS u ON u.UserId = f.OwnerId;

    UPDATE seed SET FacilityId = f.FacilityId
    FROM @Facilities AS seed JOIN dbo.Facilities AS f ON f.FacilityCode = seed.FacilityCode;

    INSERT INTO dbo.FacilityPolicies (
        FacilityId, DepositPercent, MinBookingMinutes, MaxBookingMinutes, SlotMinutes, MaxAdvanceDays,
        HoldMinutes, VerificationMinutes, FreeCancelHours, PartialCancelHours, PartialRefundPercent,
        NoShowMinutes, EarlyCheckInMinutes, UpdatedAt
    )
    SELECT FacilityId, CASE WHEN FacilityNo = 9 THEN 0 ELSE 20 + 5 * (FacilityNo % 5) END,
           60, 360, CASE WHEN FacilityNo % 3 = 0 THEN 60 ELSE 30 END,
           30, 30, 30, 24, 6, 50, 30, 15, DATEADD(DAY, 3, @BaseDate)
    FROM @Facilities;

    INSERT INTO dbo.FacilityStaffs (FacilityId, UserId, EmployeeCode, Position, Status, JoinedAt, EndedAt, CreatedBy)
    SELECT f.FacilityId, a.UserId, assignment.EmployeeCode, assignment.Position, assignment.Status,
           DATEADD(DAY, 4, @BaseDate),
           CASE WHEN assignment.Status = 'Resigned' THEN DATEADD(DAY, -5, @TodayUtc) END, f.OwnerId
    FROM @Facilities AS f
    CROSS APPLY (VALUES
        (f.FacilityNo, 'NV01', N'Lễ tân', 'Active'),
        (f.FacilityNo % 12 + 1, 'NV02', N'Hỗ trợ sân',
            CASE f.FacilityNo % 3 WHEN 0 THEN 'Resigned' WHEN 1 THEN 'Suspended' ELSE 'Active' END)
    ) AS assignment(StaffNo, EmployeeCode, Position, Status)
    JOIN @Accounts AS a ON a.RoleName = 'Staff' AND a.AccountNo = assignment.StaffNo;

    DECLARE @Sports table (
        SportNo int PRIMARY KEY, CategoryName nvarchar(100), Description nvarchar(500),
        CourtSize nvarchar(50), SurfaceType nvarchar(100), Capacity int, IsIndoor bit, BasePrice int, IsActive bit
    );
    INSERT INTO @Sports VALUES
        (1,N'Cầu lông',N'Sân cầu lông theo giờ',N'13,4 × 6,1 m',N'Thảm PVC',4,1,110000,1),
        (2,N'Bóng đá',N'Sân bóng đá mini',N'40 × 20 m',N'Cỏ nhân tạo',10,0,280000,1),
        (3,N'Pickleball',N'Sân pickleball theo giờ',N'13,4 × 6,1 m',N'Acrylic',4,1,150000,1),
        (4,N'Tennis',N'Sân quần vợt ngoài trời',N'23,8 × 11 m',N'Sân cứng',4,0,170000,1),
        (5,N'Bóng rổ',N'Sân bóng rổ tiêu chuẩn',N'28 × 15 m',N'Cao su',10,1,180000,1),
        (6,N'Bóng chuyền',N'Sân tập bóng chuyền',N'18 × 9 m',N'Sàn gỗ',12,1,160000,1),
        (7,N'Bóng bàn (mẫu)',N'Danh mục mẫu đang ẩn',NULL,NULL,NULL,1,0,0),
        (8,N'Futsal (mẫu)',N'Danh mục mẫu đang ẩn',NULL,NULL,NULL,1,0,0);

    INSERT INTO dbo.SportCategories (CategoryName, Description, IsActive, CreatedAt)
    SELECT s.CategoryName, s.Description, s.IsActive, @BaseDate FROM @Sports AS s
    WHERE NOT EXISTS (SELECT 1 FROM dbo.SportCategories AS c WHERE c.CategoryName = s.CategoryName);

    DECLARE @Courts table (FacilityNo int, CourtNo int, CourtId int NULL, CourtCode varchar(20), PRIMARY KEY (FacilityNo,CourtNo));
    INSERT INTO @Courts (FacilityNo, CourtNo, CourtCode)
    SELECT f.FacilityNo, n.Number, CONCAT('SAN-', RIGHT(CONCAT('0', n.Number), 2))
    FROM @Facilities AS f CROSS JOIN @Numbers AS n WHERE n.Number <= 5;

    INSERT INTO dbo.Courts (
        FacilityId, CategoryId, CourtCode, CourtName, Description, CourtSize, SurfaceType,
        IsIndoor, Capacity, BasePrice, Status, CreatedAt
    )
    SELECT f.FacilityId, category.CategoryId, c.CourtCode, CONCAT(N'Sân ', s.CategoryName, N' ', c.CourtNo),
           s.Description, s.CourtSize, s.SurfaceType, s.IsIndoor, s.Capacity,
           s.BasePrice + 5000 * (c.FacilityNo % 4 + c.CourtNo),
           CASE WHEN c.CourtNo < 5 THEN 'Active' WHEN c.FacilityNo % 2 = 0 THEN 'Inactive' ELSE 'Maintenance' END,
           DATEADD(DAY, 4, @BaseDate)
    FROM @Courts AS c
    JOIN @Facilities AS f ON f.FacilityNo = c.FacilityNo
    JOIN @Sports AS s ON s.SportNo = (c.FacilityNo + c.CourtNo - 2) % 6 + 1
    JOIN dbo.SportCategories AS category ON category.CategoryName = s.CategoryName;

    UPDATE seed SET CourtId = c.CourtId
    FROM @Courts AS seed JOIN @Facilities AS f ON f.FacilityNo = seed.FacilityNo
    JOIN dbo.Courts AS c ON c.FacilityId = f.FacilityId AND c.CourtCode = seed.CourtCode;

    INSERT INTO dbo.CourtImages (CourtId, ImageUrl, IsPrimary, DisplayOrder, UploadedAt)
    SELECT c.CourtId, CONCAT(N'https://placehold.co/960x540/png?text=', f.FacilityCode, '+', c.CourtCode, '+', image.Label),
           image.IsPrimary, image.DisplayOrder, DATEADD(DAY, 4, @BaseDate)
    FROM @Courts AS c JOIN @Facilities AS f ON f.FacilityNo = c.FacilityNo
    CROSS JOIN (VALUES ('Mat+san',1,0), ('Goc+san',0,1)) AS image(Label, IsPrimary, DisplayOrder);

    INSERT INTO dbo.CourtPricingRules (
        CourtId, RuleName, RuleType, DayOfWeek, SpecialDate, StartTime, EndTime,
        PricePerHour, EffectiveFrom, EffectiveTo, IsActive, CreatedAt
    )
    SELECT c.CourtId, r.RuleName, r.RuleType, r.DayOfWeek, r.SpecialDate, r.StartTime, r.EndTime,
           c.BasePrice + r.PriceDelta, COALESCE(r.SpecialDate, CONVERT(date, @BaseDate)), r.SpecialDate,
           r.IsActive, DATEADD(DAY, 4, @BaseDate)
    FROM @Courts AS seed JOIN dbo.Courts AS c ON c.CourtId = seed.CourtId
    CROSS JOIN (VALUES
        (N'Tối thứ Bảy','Weekly',6,NULL,'18:00','22:00',40000,1),
        (N'Tối Chủ nhật','Weekly',0,NULL,'18:00','22:00',35000,1),
        (N'Giá ngày hội thể thao','SpecialDate',NULL,DATEADD(DAY, 7, @Today),'18:00','22:00',55000,1),
        (N'Khuyến mãi cũ','Weekly',3,NULL,'09:00','12:00',-10000,0)
    ) AS r(RuleName, RuleType, DayOfWeek, SpecialDate, StartTime, EndTime, PriceDelta, IsActive);

    INSERT INTO dbo.CourtMaintenanceSchedules (
        CourtId, StartDateTime, EndDateTime, Reason, Status, CreatedBy, CreatedAt, CompletedAt
    )
    SELECT c.CourtId, DATEADD(HOUR, m.StartHour, days.DayUtc), DATEADD(HOUR, m.StartHour + 2, days.DayUtc),
           m.Reason, m.Status, f.OwnerId, DATEADD(DAY, -14, @TodayUtc),
           CASE WHEN m.Status = 'Completed' THEN DATEADD(HOUR, m.StartHour + 2, days.DayUtc) END
    FROM @Courts AS c JOIN @Facilities AS f ON f.FacilityNo = c.FacilityNo
    JOIN (VALUES
        (4, 5,6,'Scheduled',N'Kiểm tra đèn và vệ sinh mặt sân.'),
        (5,CASE WHEN @LocalHour < 6 THEN -1 ELSE 0 END,
            CASE WHEN @LocalHour < 6 OR @LocalHour > 20 THEN 20 ELSE @LocalHour END,
            'InProgress',N'Thay lưới và kiểm tra thiết bị.'),
        (5,-6,9,'Completed',N'Vệ sinh và kẻ lại vạch sân.'),
        (5,-2,9,'Cancelled',N'Đã chuyển lịch bảo trì.')
    ) AS m(CourtNo, DayOffset, StartHour, Status, Reason) ON m.CourtNo = c.CourtNo
    CROSS APPLY (VALUES (DATEADD(DAY, m.DayOffset, @TodayUtc))) AS days(DayUtc);

    INSERT INTO dbo.Services (FacilityId, ServiceCode, ServiceName, ServiceType, Unit, UnitPrice, IsActive, CreatedAt)
    SELECT f.FacilityId, s.ServiceCode, s.ServiceName, s.ServiceType, s.Unit, s.UnitPrice,
           s.IsActive, DATEADD(DAY, 4, @BaseDate)
    FROM @Facilities AS f
    CROSS JOIN (VALUES
        ('NUOC',N'Nước suối 500 ml','Sale',N'Chai',10000,1),
        ('DIENGIAI',N'Nước điện giải','Sale',N'Chai',20000,1),
        ('KHAN',N'Thuê khăn thể thao','Rental',N'Cái',15000,1),
        ('DUNGCU',N'Thuê bộ dụng cụ','Rental',N'Bộ',30000,1),
        ('TUDO',N'Thuê tủ đồ','Rental',N'Ngăn',10000,1),
        ('BANGCO',N'Băng cổ tay','Sale',N'Cặp',35000,0)
    ) AS s(ServiceCode, ServiceName, ServiceType, Unit, UnitPrice, IsActive);

    -- Hai lượt mỗi cơ sở mỗi ngày trong 60 ngày qua và 14 ngày tới,
    -- cộng các đơn mẫu cho thao tác vận hành tức thời.
    DECLARE @Schedule table (
        DayOffset int, SlotNo int, FacilityNo int, CourtNo int, StartHour int, DurationMinutes int,
        Status varchar(30), PRIMARY KEY (DayOffset, SlotNo, FacilityNo)
    );
    INSERT INTO @Schedule
    SELECT days.DayOffset, slot.SlotNo, f.FacilityNo, (n.Number + f.FacilityNo + slot.SlotNo) % 4 + 1,
           slot.StartHour, CASE WHEN (n.Number + f.FacilityNo) % 4 = 0 THEN 120 ELSE 60 END,
           CASE
               WHEN days.DayOffset > 0 THEN 'Confirmed'
               WHEN outcomes.Outcome IN (0,1) THEN 'Cancelled'
               WHEN outcomes.Outcome = 2 AND f.FacilityNo <> 9 THEN 'Expired'
               WHEN outcomes.Outcome = 3 THEN 'NoShow'
               ELSE 'Completed'
           END
    FROM @Facilities AS f CROSS JOIN @Numbers AS n
    CROSS JOIN (VALUES (1,8),(2,18)) AS slot(SlotNo, StartHour)
    CROSS APPLY (VALUES (-n.Number),(CASE WHEN n.Number <= 14 THEN n.Number END)) AS days(DayOffset)
    CROSS APPLY (VALUES ((n.Number * 3 + f.FacilityNo + slot.SlotNo) % 11)) AS outcomes(Outcome)
    WHERE f.Status = 'Active' AND n.Number <= 60 AND days.DayOffset IS NOT NULL;

    INSERT INTO @Schedule
    SELECT slot.DayOffset, slot.SlotNo, f.FacilityNo, slot.CourtNo, slot.StartHour, 60, slot.Status
    FROM @Facilities AS f
    CROSS JOIN (VALUES
        (0,  3, 1, 12, 'Confirmed'),
        (CASE WHEN @LocalHour < 6 THEN -1 ELSE 0 END, 4, 4,
            CASE WHEN @LocalHour < 6 OR @LocalHour > 21 THEN 21 ELSE @LocalHour END, 'CheckedIn'),
        (-1, 5, 3, 14, 'AwaitingPayment'),
        (1,  6, 1, 14, 'PendingDeposit'),
        (1,  7, 2, 16, 'PendingVerification')
    ) AS slot(DayOffset, SlotNo, CourtNo, StartHour, Status)
    WHERE f.Status = 'Active' AND (f.FacilityNo <> 9 OR slot.SlotNo < 6);

    SELECT booking.BookingCode, c.CourtId, f.FacilityId, f.FacilityNo, slot.DayOffset, slot.SlotNo,
           slot.Status, source.BookingSource, customer.UserId AS CustomerId, customer.FullName AS CustomerName,
           customer.PhoneNumber AS CustomerPhone, staff.UserId AS OperatorId,
           COALESCE(customer.UserId, staff.UserId) AS CreatedBy, timing.CreatedAt, times.StartAt,
           DATEADD(MINUTE, slot.DurationMinutes, times.StartAt) AS OriginalEndAt,
           DATEADD(MINUTE, slot.DurationMinutes + extension.Minutes, times.StartAt) AS EndAt,
           slot.DurationMinutes, extension.Minutes AS ExtensionMinutes,
           p.DepositPercent, p.HoldMinutes, p.VerificationMinutes, p.NoShowMinutes,
           matchedPrice.PricingRuleId, rate.PricePerHour, amount.CourtAmount,
           ROUND(rate.PricePerHour * extension.Minutes / 60.0, 2) AS ExtensionAmount,
           ROUND(amount.CourtAmount * p.DepositPercent / 100.0, 2) AS DepositRequired,
           cancellation.CancelledAt, cancellation.RefundPercent,
           (SELECT p.DepositPercent, p.MinBookingMinutes, p.MaxBookingMinutes, p.SlotMinutes, p.MaxAdvanceDays,
                   p.HoldMinutes, p.VerificationMinutes, p.FreeCancelHours, p.PartialCancelHours,
                   p.PartialRefundPercent, p.NoShowMinutes, p.EarlyCheckInMinutes
            FOR JSON PATH, WITHOUT_ARRAY_WRAPPER) AS PolicySnapshot
    INTO #SeedBookings
    FROM @Schedule AS slot
    JOIN @Facilities AS f ON f.FacilityNo = slot.FacilityNo
    JOIN @Courts AS c ON c.FacilityNo = slot.FacilityNo AND c.CourtNo = slot.CourtNo
    JOIN dbo.Courts AS court ON court.CourtId = c.CourtId
    JOIN dbo.FacilityPolicies AS p ON p.FacilityId = f.FacilityId
    JOIN @Accounts AS staff ON staff.RoleName = 'Staff' AND staff.AccountNo = f.FacilityNo
    CROSS APPLY (VALUES (DATEADD(DAY, slot.DayOffset, @Today), DATEADD(HOUR, slot.StartHour, DATEADD(DAY, slot.DayOffset, @TodayUtc)))) AS times(PlayDate, StartAt)
    CROSS APPLY (VALUES (CONCAT('DBK-', f.FacilityNo, '-', slot.DayOffset + 100, '-', slot.SlotNo))) AS booking(BookingCode)
    CROSS APPLY (VALUES (CASE
        WHEN slot.Status IN ('PendingDeposit','PendingVerification','Expired') THEN 'Online'
        WHEN (ABS(slot.DayOffset) + slot.SlotNo + f.FacilityNo) % 7 = 0 THEN 'WalkIn'
        WHEN (ABS(slot.DayOffset) + slot.SlotNo + f.FacilityNo) % 7 = 1 THEN 'Phone'
        ELSE 'Online' END)) AS source(BookingSource)
    LEFT JOIN @Accounts AS customer ON customer.RoleName = 'Customer' AND source.BookingSource = 'Online'
        AND customer.AccountNo = CASE WHEN slot.SlotNo >= 6 OR (slot.DayOffset = -1 AND slot.SlotNo = 1) THEN f.FacilityNo
            ELSE 1 + (ABS(slot.DayOffset) * 11 + f.FacilityNo * 7 + slot.SlotNo) % 100 END
    CROSS APPLY (VALUES (CASE
        WHEN slot.Status IN ('PendingDeposit','PendingVerification') OR slot.DayOffset > 0 THEN DATEADD(MINUTE, -10, @Now)
        WHEN source.BookingSource = 'WalkIn' AND slot.Status IN ('CheckedIn','AwaitingPayment','Completed')
            THEN DATEADD(MINUTE, -20, times.StartAt)
        ELSE DATEADD(DAY, -3, times.StartAt) END)) AS timing(CreatedAt)
    CROSS APPLY (VALUES (CASE WHEN slot.Status IN ('Completed','AwaitingPayment')
        AND (ABS(slot.DayOffset) + slot.SlotNo + f.FacilityNo) % 3 = 0 THEN p.SlotMinutes ELSE 0 END)) AS extension(Minutes)
    OUTER APPLY (
        SELECT TOP (1) r.PricingRuleId, r.PricePerHour
        FROM dbo.CourtPricingRules AS r
        WHERE r.CourtId = c.CourtId AND r.IsActive = 1 AND r.EffectiveFrom <= times.PlayDate
          AND (r.EffectiveTo IS NULL OR r.EffectiveTo >= times.PlayDate)
          AND (r.SpecialDate = times.PlayDate OR r.DayOfWeek = DATEDIFF(DAY, '19000107', times.PlayDate) % 7)
          AND r.StartTime <= TIMEFROMPARTS(slot.StartHour,0,0,0,0)
          AND r.EndTime >= CONVERT(time(0), DATEADD(MINUTE, slot.DurationMinutes + extension.Minutes,
                                                      DATEADD(HOUR, slot.StartHour, CONVERT(datetime2(0), times.PlayDate))))
        ORDER BY CASE r.RuleType WHEN 'SpecialDate' THEN 0 ELSE 1 END
    ) AS matchedPrice
    CROSS APPLY (VALUES (COALESCE(matchedPrice.PricePerHour, court.BasePrice))) AS rate(PricePerHour)
    CROSS APPLY (VALUES (ROUND(rate.PricePerHour * slot.DurationMinutes / 60.0, 2))) AS amount(CourtAmount)
    CROSS APPLY (VALUES (ABS(slot.DayOffset) % 3)) AS refund(WindowNo)
    CROSS APPLY (VALUES (
        CASE WHEN slot.Status = 'Cancelled' THEN DATEADD(HOUR, CASE refund.WindowNo WHEN 0 THEN -48 WHEN 1 THEN -12 ELSE -2 END, times.StartAt) END,
        CASE refund.WindowNo WHEN 0 THEN 100 WHEN 1 THEN p.PartialRefundPercent ELSE 0 END
    )) AS cancellation(CancelledAt, RefundPercent);

    SELECT b.BookingCode, b.FacilityId, s.ServiceId, s.ServiceName, s.ServiceType, s.UnitPrice,
           CASE WHEN s.ServiceType = 'Sale' THEN 1 + (ABS(b.DayOffset) + b.FacilityNo) % 4 ELSE 1 END AS Quantity,
           CASE WHEN s.ServiceType = 'Rental' AND b.Status <> 'CheckedIn' THEN 1 ELSE 0 END AS ReturnedQuantity
    INTO #SeedServices
    FROM #SeedBookings AS b JOIN dbo.Services AS s ON s.FacilityId = b.FacilityId
    WHERE b.Status IN ('CheckedIn','AwaitingPayment','Completed')
      AND (s.ServiceCode = 'NUOC' OR (s.ServiceCode = 'DUNGCU' AND (b.DayOffset + b.FacilityNo) % 2 = 0));

    INSERT INTO dbo.Bookings (
        BookingCode, FacilityId, CourtId, CustomerId, CustomerName, CustomerPhone, BookingSource,
        StartDateTime, EndDateTime, ActualCheckIn, ActualCheckOut, CourtAmount, ExtensionAmount, ServiceAmount,
        DepositPercent, DepositRequired, CancellationFee, PolicySnapshot, Status, HoldExpiresAt,
        CancelReason, CancelledAt, CancelledBy, CreatedBy, CreatedAt, Note
    )
    SELECT b.BookingCode, b.FacilityId, b.CourtId, b.CustomerId,
           COALESCE(b.CustomerName, CASE b.BookingSource WHEN 'Phone' THEN N'Khách đặt qua điện thoại' ELSE N'Khách vãng lai' END),
           COALESCE(b.CustomerPhone, CONCAT('090199', RIGHT(CONCAT('000', b.FacilityNo), 3), b.SlotNo)), b.BookingSource,
           b.StartAt, b.EndAt,
           CASE WHEN b.Status IN ('CheckedIn','AwaitingPayment','Completed') THEN b.StartAt END,
           CASE WHEN b.Status IN ('AwaitingPayment','Completed') THEN b.EndAt END,
           b.CourtAmount, b.ExtensionAmount, COALESCE(s.Total, 0), b.DepositPercent, b.DepositRequired,
           CASE WHEN b.Status = 'Cancelled' THEN b.DepositRequired - ROUND(b.DepositRequired * b.RefundPercent / 100.0, 2) ELSE 0 END,
           b.PolicySnapshot, b.Status,
           CASE b.Status
               WHEN 'PendingDeposit' THEN DATEADD(MINUTE, b.HoldMinutes, b.CreatedAt)
               WHEN 'PendingVerification' THEN DATEADD(MINUTE, b.VerificationMinutes + 5, b.CreatedAt)
               WHEN 'Expired' THEN DATEADD(MINUTE, b.HoldMinutes, b.CreatedAt)
           END,
           CASE WHEN b.Status = 'Cancelled' THEN N'Khách thay đổi kế hoạch sử dụng sân.' END, b.CancelledAt,
           CASE WHEN b.Status = 'Cancelled' THEN b.CreatedBy END,
           b.CreatedBy, b.CreatedAt, N'Đơn mẫu kiểm thử.'
    FROM #SeedBookings AS b
    OUTER APPLY (SELECT SUM(s.Quantity * s.UnitPrice) AS Total FROM #SeedServices AS s WHERE s.BookingCode = b.BookingCode) AS s;

    SELECT live.BookingId, live.ServiceAmount, live.HoldExpiresAt, live.CancellationFee, b.*,
           CASE WHEN b.DepositRequired = 0 OR b.Status = 'PendingDeposit' THEN NULL
                WHEN b.Status = 'PendingVerification' THEN 'Pending'
                WHEN b.Status = 'Expired' AND b.DayOffset % 2 = 0 THEN 'Rejected'
                WHEN b.Status IN ('Confirmed','CheckedIn','AwaitingPayment','Completed','Cancelled','NoShow') THEN 'Confirmed'
           END AS DepositStatus,
           CASE WHEN b.BookingSource = 'Online' THEN 'BankTransfer' ELSE 'Cash' END AS DepositMethod,
           DATEADD(MINUTE, 5, b.CreatedAt) AS DepositSubmittedAt,
           DATEADD(MINUTE, 7, b.CreatedAt) AS DepositReviewedAt
    INTO #SeedLedger
    FROM #SeedBookings AS b JOIN dbo.Bookings AS live ON live.BookingCode = b.BookingCode;

    INSERT INTO dbo.BookingPriceDetails (
        BookingId, CourtId, PricingRuleId, PriceType, StartDateTime, EndDateTime,
        DurationMinutes, PricePerHour, Amount, CreatedAt
    )
    SELECT b.BookingId, b.CourtId, b.PricingRuleId, line.PriceType, line.StartAt, line.EndAt,
           line.DurationMinutes, b.PricePerHour, line.Amount,
           CASE line.PriceType WHEN 'Original' THEN b.CreatedAt ELSE DATEADD(MINUTE, 15, b.StartAt) END
    FROM #SeedLedger AS b
    CROSS APPLY (VALUES
        ('Original', b.StartAt, b.OriginalEndAt, b.DurationMinutes, b.CourtAmount),
        ('Extension', b.OriginalEndAt, b.EndAt, b.ExtensionMinutes, b.ExtensionAmount)
    ) AS line(PriceType, StartAt, EndAt, DurationMinutes, Amount)
    WHERE line.DurationMinutes > 0;

    INSERT INTO dbo.BookingServices (
        BookingId, FacilityId, ServiceId, ServiceName, ServiceType, Quantity, UnitPrice,
        ReturnedQuantity, AddedBy, AddedAt
    )
    SELECT b.BookingId, s.FacilityId, s.ServiceId, s.ServiceName, s.ServiceType,
           s.Quantity, s.UnitPrice, s.ReturnedQuantity, b.OperatorId, b.StartAt
    FROM #SeedServices AS s JOIN #SeedLedger AS b ON b.BookingCode = s.BookingCode;

    INSERT INTO dbo.Payments (
        PaymentCode, BookingId, PaymentType, PaymentMethod, Amount, Status, TransactionReference, ProofImageUrl,
        RecipientBankName, RecipientAccountNumber, RecipientAccountName, OccurredAt, CreatedBy, CreatedAt, ConfirmedBy, ConfirmedAt
    )
    SELECT CONCAT(b.BookingCode, '-', payment.CodeSuffix), b.BookingId, payment.PaymentType, payment.Method,
           payment.Amount, payment.Status, CONCAT('REF-', b.BookingCode, '-', payment.CodeSuffix),
           CASE WHEN payment.Status = 'Pending' THEN N'https://placehold.co/800x600/png?text=Chuyen+khoan+mau' END,
           CASE WHEN payment.Method = 'BankTransfer' THEN f.BankName END,
           CASE WHEN payment.Method = 'BankTransfer' THEN f.BankAccountNumber END,
           CASE WHEN payment.Method = 'BankTransfer' THEN f.BankAccountName END,
           payment.ConfirmedAt, payment.CreatedBy, payment.CreatedAt,
           CASE WHEN payment.Status = 'Confirmed' THEN b.OperatorId END, payment.ConfirmedAt
    FROM #SeedLedger AS b JOIN dbo.Facilities AS f ON f.FacilityId = b.FacilityId
    CROSS APPLY (VALUES (
        b.CourtAmount + b.ExtensionAmount + b.ServiceAmount - b.DepositRequired, DATEADD(MINUTE, 2, b.EndAt)
    )) AS final(Balance, PaidAt)
    CROSS APPLY (VALUES
        ('D','Deposit',b.DepositMethod,b.DepositRequired,b.DepositStatus,b.CreatedBy,b.DepositSubmittedAt,
            CASE WHEN b.DepositStatus = 'Confirmed' THEN b.DepositReviewedAt END),
        ('F','FinalPayment',CASE WHEN b.FacilityNo % 2 = 0 THEN 'BankTransfer' ELSE 'Cash' END,
            CASE WHEN b.Status = 'AwaitingPayment' THEN ROUND(final.Balance / 3.0, 2) ELSE final.Balance END,
            CASE WHEN b.Status = 'Completed' OR (b.Status = 'AwaitingPayment' AND b.FacilityNo % 3 = 0) THEN 'Confirmed' END,
            b.OperatorId, final.PaidAt, final.PaidAt)
    ) AS payment(CodeSuffix, PaymentType, Method, Amount, Status, CreatedBy, CreatedAt, ConfirmedAt)
    WHERE payment.Status IS NOT NULL AND payment.Amount > 0;

    INSERT INTO dbo.Payments (
        PaymentCode, BookingId, PaymentType, PaymentMethod, Amount, Status, TransactionReference, RelatedPaymentId,
        OccurredAt, CreatedBy, CreatedAt, ConfirmedBy, ConfirmedAt
    )
    SELECT CONCAT(b.BookingCode, '-R'), b.BookingId, 'Refund', deposit.PaymentMethod, deposit.Amount - b.CancellationFee,
           'Confirmed', CONCAT('REF-', b.BookingCode, '-R'), deposit.PaymentId,
           t.RefundedAt, b.OperatorId, t.RefundedAt, b.OperatorId, t.RefundedAt
    FROM #SeedLedger AS b JOIN dbo.Payments AS deposit ON deposit.PaymentCode = CONCAT(b.BookingCode, '-D')
    CROSS APPLY (VALUES (DATEADD(MINUTE, 15, b.CancelledAt))) AS t(RefundedAt)
    WHERE b.Status = 'Cancelled' AND b.DayOffset % 4 <> 0 AND deposit.Amount > b.CancellationFee;

    INSERT INTO dbo.BookingStatusHistories (BookingId, OldStatus, NewStatus, ChangedBy, Reason, ChangedAt)
    SELECT b.BookingId, event.OldStatus, event.NewStatus, event.Actor, event.Reason, event.ChangedAt
    FROM #SeedLedger AS b
    CROSS APPLY (VALUES
        (CAST(NULL AS varchar(30)), CASE WHEN b.DepositRequired = 0 THEN 'Confirmed' ELSE 'PendingDeposit' END,
            b.CreatedBy, N'Tạo đơn.', b.CreatedAt),
        ('PendingDeposit','PendingVerification',b.CustomerId,N'Khách gửi xác nhận chuyển cọc.',
            CASE WHEN b.DepositStatus IS NOT NULL AND b.DepositMethod = 'BankTransfer' THEN b.DepositSubmittedAt END),
        ('PendingVerification','PendingDeposit',b.OperatorId,N'Mã tham chiếu cọc chưa hợp lệ.',
            CASE WHEN b.DepositStatus = 'Rejected' THEN b.DepositReviewedAt END),
        (CASE WHEN b.DepositMethod = 'BankTransfer' THEN 'PendingVerification' ELSE 'PendingDeposit' END,
            'Confirmed',b.OperatorId,N'Đã nhận tiền cọc.',
            CASE WHEN b.DepositStatus = 'Confirmed' THEN b.DepositReviewedAt END),
        ('Confirmed','CheckedIn',b.OperatorId,N'Khách đến sân.',
            CASE WHEN b.Status IN ('CheckedIn','AwaitingPayment','Completed') THEN b.StartAt END),
        ('CheckedIn','AwaitingPayment',b.OperatorId,N'Đã trả sân.',
            CASE WHEN b.Status IN ('AwaitingPayment','Completed') THEN b.EndAt END),
        ('AwaitingPayment','Completed',b.OperatorId,N'Đã thu đủ.',
            CASE WHEN b.Status = 'Completed' THEN DATEADD(MINUTE, 2, b.EndAt) END),
        ('Confirmed','Cancelled',b.CreatedBy,N'Đã hủy lịch theo yêu cầu.',b.CancelledAt),
        ('PendingDeposit','Expired',NULL,N'Đã hết thời gian giữ chỗ hoặc xác minh.',
            CASE WHEN b.Status = 'Expired' THEN b.HoldExpiresAt END),
        ('Confirmed','NoShow',b.OperatorId,N'Khách không đến.',
            CASE WHEN b.Status = 'NoShow' THEN DATEADD(MINUTE, b.NoShowMinutes, b.StartAt) END)
    ) AS event(OldStatus, NewStatus, Actor, Reason, ChangedAt)
    WHERE event.ChangedAt IS NOT NULL;

    ;WITH RecentBookings AS (
        SELECT b.*, ROW_NUMBER() OVER (PARTITION BY b.FacilityId ORDER BY b.EndAt DESC, b.BookingId) AS ComplaintNo
        FROM #SeedLedger AS b WHERE b.CustomerId IS NOT NULL AND b.Status = 'Completed'
    )
    INSERT INTO dbo.Complaints (
        CustomerId, FacilityId, BookingId, Title, Description, EvidenceUrl,
        Status, AdminResponse, ResolvedBy, CreatedAt, ResolvedAt
    )
    SELECT b.CustomerId, b.FacilityId, b.BookingId, c.Title, c.Description,
           N'https://placehold.co/800x600/png?text=Anh+phan+anh+mau', c.Status, c.Response,
           CASE WHEN c.Response IS NOT NULL THEN @AdminId END, DATEADD(MINUTE, 30, b.EndAt),
           CASE WHEN c.Response IS NOT NULL THEN DATEADD(MINUTE, 90, b.EndAt) END
    FROM RecentBookings AS b
    JOIN (VALUES
        (1,N'Góp ý về ánh sáng',N'Một số đèn ở góc sân khá tối.','Pending',NULL),
        (2,N'Kiểm tra lại giờ giao sân',N'Khách phải chờ bàn giao sân.','Processing',NULL),
        (3,N'Vệ sinh khu thay đồ',N'Khu thay đồ cần được vệ sinh thường xuyên hơn.','Resolved',N'Cơ sở đã bổ sung lịch vệ sinh.'),
        (4,N'Kiểm tra khoản thuê dụng cụ',N'Khách đề nghị đối chiếu chi phí thuê.','Rejected',N'Đã đối chiếu hóa đơn và xác nhận khoản thu đúng.'),
        (5,N'Bổ sung khu vực để xe',N'Chỗ để xe thiếu vào khung giờ đông.','Pending',NULL),
        (6,N'Kiểm tra mặt sân',N'Mặt sân trơn gần lối ra vào.','Resolved',N'Cơ sở đã xử lý và kiểm tra lại mặt sân.')
    ) AS c(ComplaintNo, Title, Description, Status, Response) ON c.ComplaintNo = b.ComplaintNo;

    INSERT INTO dbo.AuditLogs (UserId, FacilityId, Action, EntityName, EntityId, NewValues, CreatedAt)
    SELECT h.ChangedBy, b.FacilityId, h.NewStatus, 'Booking', CONVERT(varchar(50), b.BookingId),
           (SELECT h.OldStatus, h.NewStatus FOR JSON PATH, WITHOUT_ARRAY_WRAPPER), h.ChangedAt
    FROM #SeedLedger AS b JOIN dbo.BookingStatusHistories AS h ON h.BookingId = b.BookingId
    WHERE h.NewStatus IN ('Confirmed','Completed','Cancelled','NoShow');

    INSERT INTO dbo.AuditLogs (UserId, FacilityId, Action, EntityName, EntityId, NewValues, CreatedAt)
    SELECT @AdminId, f.FacilityId, CASE a.Status WHEN 'Approved' THEN 'Approve' ELSE 'Reject' END,
           'OwnerApplication', CONVERT(varchar(50), a.ApplicationId),
           (SELECT a.Status FOR JSON PATH, WITHOUT_ARRAY_WRAPPER), a.ReviewedAt
    FROM dbo.OwnerApplications AS a JOIN @Accounts AS u ON u.UserId = a.ApplicantId
    LEFT JOIN dbo.Facilities AS f ON f.ApplicationId = a.ApplicationId
    WHERE a.ReviewedAt IS NOT NULL;

    INSERT INTO dbo.AuditLogs (UserId, FacilityId, Action, EntityName, EntityId, NewValues, CreatedAt)
    SELECT c.ResolvedBy, c.FacilityId, 'Resolve', 'Complaint', CONVERT(varchar(50), c.ComplaintId),
           (SELECT c.Status FOR JSON PATH, WITHOUT_ARRAY_WRAPPER), c.ResolvedAt
    FROM dbo.Complaints AS c JOIN #SeedLedger AS b ON b.BookingId = c.BookingId
    WHERE c.ResolvedAt IS NOT NULL;

    -- WebsiteSettings nằm trong phần mở rộng do --initialize tạo.
    IF OBJECT_ID(N'dbo.WebsiteSettings', N'U') IS NOT NULL
        EXEC sys.sp_executesql N'
            INSERT INTO dbo.WebsiteSettings ([Key], [Value])
            SELECT seed.[Key], seed.[Value]
            FROM (VALUES
                (N''SiteName'', N''SportBooking''),
                (N''SupportEmail'', N''support@sportbooking.example''),
                (N''Announcement'', N''Đặt sân và theo dõi lịch chơi trực tuyến.'')
            ) AS seed([Key], [Value])
            WHERE NOT EXISTS (SELECT 1 FROM dbo.WebsiteSettings AS s WHERE s.[Key] = seed.[Key]);';

    DECLARE @BookingCount int = (SELECT COUNT(*) FROM #SeedLedger);
    INSERT INTO dbo.AuditLogs (UserId, Action, EntityName, EntityId, NewValues, CreatedAt)
    VALUES (@AdminId, 'SeedDemoData', 'Database', @SeedId,
            (SELECT @BookingCount AS Bookings FOR JSON PATH, WITHOUT_ARRAY_WRAPPER), @Now);

    DROP TABLE #SeedLedger, #SeedServices, #SeedBookings;
    COMMIT TRANSACTION;

    SELECT 139 AS UsersAdded, 12 AS FacilitiesAdded, 60 AS CourtsAdded, @BookingCount AS BookingsAdded;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
