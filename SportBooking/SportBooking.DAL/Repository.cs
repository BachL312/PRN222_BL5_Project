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

    public Task<int> SaveAsync(CancellationToken ct = default) => context.SaveChangesAsync(ct);

    public Task<IDbContextTransaction> TransactionAsync(CancellationToken ct = default) =>
        context.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
    // CourtId participates in an alternate key; reload after a set-based update.
    public async Task RelocateAsync(long id, int courtId, DateTime start, DateTime end, decimal amount, decimal deposit)
    {
        await context.Bookings.Where(b => b.BookingId == id).ExecuteUpdateAsync(s => s
            .SetProperty(b => b.CourtId, courtId).SetProperty(b => b.StartDateTime, start).SetProperty(b => b.EndDateTime, end)
            .SetProperty(b => b.CourtAmount, amount).SetProperty(b => b.DepositRequired, deposit).SetProperty(b => b.UpdatedAt, DateTime.UtcNow));
        context.ChangeTracker.Clear();
    }
}
