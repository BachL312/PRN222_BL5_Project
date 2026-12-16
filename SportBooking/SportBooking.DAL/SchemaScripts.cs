namespace SportBooking.DAL;

public static class SchemaScripts
{
    public static readonly string[] Statements = [
        """
        IF OBJECT_ID(N'dbo.WebsiteSettings', N'U') IS NULL
        CREATE TABLE dbo.WebsiteSettings ([Key] nvarchar(100) NOT NULL PRIMARY KEY, [Value] nvarchar(1000) NOT NULL);
        IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE parent_object_id = OBJECT_ID(N'dbo.Complaints')
            AND name IN (N'FK_Complaints_OwnBooking', N'FK_Complaints_BookingCustomerFacility'))
        ALTER TABLE dbo.Complaints ADD CONSTRAINT FK_Complaints_OwnBooking
        FOREIGN KEY (BookingId, CustomerId, FacilityId) REFERENCES dbo.Bookings (BookingId, CustomerId, FacilityId);
        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Payments_ConfirmedReference' AND object_id = OBJECT_ID(N'dbo.Payments'))
        CREATE UNIQUE INDEX UX_Payments_ConfirmedReference ON dbo.Payments(TransactionReference)
        WHERE Status = 'Confirmed' AND TransactionReference IS NOT NULL;
        """,
        """
        CREATE OR ALTER VIEW dbo.View_BookingPaymentSummary AS
        SELECT b.BookingId, b.FacilityId, b.BookingCode, b.Status,
            b.CourtAmount + b.ExtensionAmount + b.ServiceAmount AS TotalAmount,
            COALESCE(p.NetReceived, 0) AS NetReceived,
            b.CourtAmount + b.ExtensionAmount + b.ServiceAmount - COALESCE(p.NetReceived, 0) AS Balance
        FROM dbo.Bookings b OUTER APPLY
        (SELECT SUM(CASE WHEN PaymentType = 'Refund' THEN -Amount ELSE Amount END) AS NetReceived
         FROM dbo.Payments WHERE BookingId = b.BookingId AND Status = 'Confirmed') p;
        """,
        """
        CREATE OR ALTER VIEW dbo.View_FacilityDailyCashFlow AS
        SELECT b.FacilityId,
            CAST(p.OccurredAt AT TIME ZONE 'UTC' AT TIME ZONE 'SE Asia Standard Time' AS date) AS BusinessDate,
            SUM(CASE WHEN p.PaymentType <> 'Refund' THEN p.Amount ELSE 0 END) AS ReceivedAmount,
            SUM(CASE WHEN p.PaymentType = 'Refund' THEN p.Amount ELSE 0 END) AS RefundedAmount,
            SUM(CASE WHEN p.PaymentType = 'Refund' THEN -p.Amount ELSE p.Amount END) AS NetCashFlow
        FROM dbo.Payments p JOIN dbo.Bookings b ON p.BookingId = b.BookingId
        WHERE p.Status = 'Confirmed' AND p.OccurredAt IS NOT NULL
        GROUP BY b.FacilityId, CAST(p.OccurredAt AT TIME ZONE 'UTC' AT TIME ZONE 'SE Asia Standard Time' AS date);
        """,
        """
        CREATE OR ALTER VIEW dbo.View_FacilityDailyRevenue AS
        SELECT FacilityId, CourtId,
            CAST(COALESCE(ActualCheckOut, EndDateTime) AT TIME ZONE 'UTC' AT TIME ZONE 'SE Asia Standard Time' AS date) AS BusinessDate,
            COUNT_BIG(*) AS CompletedBookings, SUM(CourtAmount) AS CourtRevenue,
            SUM(ExtensionAmount) AS ExtensionRevenue, SUM(ServiceAmount) AS ServiceRevenue,
            SUM(CourtAmount + ExtensionAmount + ServiceAmount) AS TotalRevenue
        FROM dbo.Bookings WHERE Status = 'Completed'
        GROUP BY FacilityId, CourtId,
            CAST(COALESCE(ActualCheckOut, EndDateTime) AT TIME ZONE 'UTC' AT TIME ZONE 'SE Asia Standard Time' AS date);
        """
    ];
}
