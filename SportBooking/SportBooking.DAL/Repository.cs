using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using SportBooking.Models;

namespace SportBooking.DAL;

// A scoped unit of work. Only DAL owns the EF context and persistence operations.
public sealed class Repository(AppDbContext context)
{
    public IQueryable<T> Query<T>() where T : class => context.Set<T>();

    public void Add<T>(T entity) where T : class => context.Set<T>().Add(entity);

    public void Remove<T>(T entity) where T : class => context.Set<T>().Remove(entity);

    public bool HasChanges() => context.ChangeTracker.HasChanges();

    public Task<int> SaveAsync(CancellationToken ct = default) => context.SaveChangesAsync(ct);

    public Task<IDbContextTransaction> TransactionAsync(CancellationToken ct = default) =>
        context.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);

    // Versions below this boundary can no longer be part of an uncommitted write.
    public Task<byte[]> ReadCommittedVersionBoundaryAsync(CancellationToken cancellationToken) =>
        context.Database.SqlQueryRaw<byte[]>("SELECT MIN_ACTIVE_ROWVERSION() AS [Value]").SingleAsync(cancellationToken);

    public IQueryable<int> QueryFacilitiesWithBookingChanges(byte[] fromVersion, byte[] toVersion) =>
        context.Database.SqlQuery<int>($"""
            SELECT booking.FacilityId AS [Value]
            FROM dbo.Bookings AS booking
            WHERE booking.RowVersion >= {fromVersion} AND booking.RowVersion < {toVersion}
            UNION
            SELECT booking.FacilityId AS [Value]
            FROM dbo.Payments AS payment
            INNER JOIN dbo.Bookings AS booking ON booking.BookingId = payment.BookingId
            WHERE payment.RowVersion >= {fromVersion} AND payment.RowVersion < {toVersion}
            """);

    // CourtId participates in an alternate key; reload after a set-based update.
    public async Task RelocateAsync(long id, int courtId, DateTime start, DateTime end, decimal amount, decimal deposit)
    {
        await context.Bookings.Where(b => b.BookingId == id).ExecuteUpdateAsync(s => s
            .SetProperty(b => b.CourtId, courtId).SetProperty(b => b.StartDateTime, start).SetProperty(b => b.EndDateTime, end)
            .SetProperty(b => b.CourtAmount, amount).SetProperty(b => b.DepositRequired, deposit).SetProperty(b => b.UpdatedAt, DateTime.UtcNow));
        context.ChangeTracker.Clear();
    }
}
