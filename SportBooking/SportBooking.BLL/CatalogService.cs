using Microsoft.EntityFrameworkCore;
using SportBooking.DAL;
using SportBooking.Models;

namespace SportBooking.BLL;

public sealed class CatalogService(Repository repository)
{
    public async Task<SearchPage> SearchAsync(SearchInput filter)
    {
        var query = repository.Query<Court>().AsNoTracking().Include(x => x.Facility).Include(x => x.Category)
            .Where(x => x.Status == "Active" && x.Facility.Status == "Active" && x.Category.IsActive && x.BasePrice > 0);
        if (!string.IsNullOrWhiteSpace(filter.Keyword))
        {
            query = query.Where(x => x.CourtName.Contains(filter.Keyword) || x.Facility.FacilityName.Contains(filter.Keyword));
        }

        if (!string.IsNullOrWhiteSpace(filter.Province))
        {
            query = query.Where(x => x.Facility.Province.Contains(filter.Province) || x.Facility.Ward.Contains(filter.Province));
        }

        if (filter.CategoryId.HasValue)
        {
            query = query.Where(x => x.CategoryId == filter.CategoryId);
        }

        if (filter.FacilityId.HasValue)
        {
            query = query.Where(x => x.FacilityId == filter.FacilityId);
        }

        if (filter.MaxPrice.HasValue)
        {
            query = query.Where(x => x.BasePrice <= filter.MaxPrice);
        }

        if (filter.Start.HasValue != filter.End.HasValue)
        {
            throw new BusinessException("Nhập cả giờ bắt đầu và kết thúc.");
        }

        if (filter.Start is DateTime start && filter.End is DateTime end)
        {
            var from = VietnamTime.Utc(start);
            var to = VietnamTime.Utc(end);
            var now = DateTime.UtcNow;
            if (from <= now || to <= from || end - start > TimeSpan.FromDays(1))
            {
                throw new BusinessException("Chọn khoảng giờ trong tương lai có thời lượng tối đa 24 giờ.");
            }

            var open = TimeOnly.FromDateTime(start);
            var close = TimeOnly.FromDateTime(end);
            var overnight = start.Date != end.Date;
            query = from court in query
                    let opening = court.OpeningTime ?? court.Facility.OpeningTime
                    let closing = court.ClosingTime ?? court.Facility.ClosingTime
                    where opening == closing || (overnight
                        ? closing < opening && open >= opening && close <= closing
                        : closing < opening ? open >= opening || close <= closing : open >= opening && close <= closing)
                    select court;
            query = query.Where(x => !x.CourtMaintenanceSchedules.Any(m => (m.Status == "Scheduled" || m.Status == "InProgress") && m.StartDateTime < to && m.EndDateTime > from) &&
                !x.Bookings.Any(b => b.StartDateTime < to && b.EndDateTime > from &&
                    (b.Status == "Confirmed" || b.Status == "CheckedIn" ||
                     (b.Status == "PendingDeposit" || b.Status == "PendingVerification") && b.HoldExpiresAt > now)));
        }

        return new(filter, await query.OrderBy(x => x.BasePrice).ThenBy(x => x.CourtId).Take(100).ToListAsync(),
            await repository.Query<SportCategory>().AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.CategoryName).ToListAsync());
    }

    public Task<Facility?> FacilityAsync(int id) => repository.Query<Facility>().AsNoTracking()
        .Include(x => x.Courts.Where(c => c.Status == "Active")).ThenInclude(c => c.Category)
        .Include(x => x.Services.Where(s => s.IsActive)).AsSplitQuery()
        .SingleOrDefaultAsync(x => x.FacilityId == id && x.Status == "Active");

    public Task<Court?> CourtAsync(int id) => repository.Query<Court>().AsNoTracking().Include(x => x.Facility)
        .Include(x => x.Category).Include(x => x.CourtPricingRules.Where(p => p.IsActive)).Include(x => x.CourtImages.Where(i => i.IsPrimary))
        .AsSplitQuery().SingleOrDefaultAsync(x => x.CourtId == id && x.Status == "Active" && x.Facility.Status == "Active");

    public async Task<List<Booking>> ScheduleAsync(int courtId, DateOnly date)
    {
        var start = VietnamTime.Utc(date.ToDateTime(TimeOnly.MinValue));
        var end = start.AddDays(1);
        var now = DateTime.UtcNow;
        return await repository.Query<Booking>().AsNoTracking().Where(x => x.CourtId == courtId && x.StartDateTime < end && x.EndDateTime > start &&
            (x.Status == "Confirmed" || x.Status == "CheckedIn" || (x.Status == "PendingDeposit" || x.Status == "PendingVerification") && x.HoldExpiresAt > now))
            .Select(x => new Booking { StartDateTime = x.StartDateTime, EndDateTime = x.EndDateTime, Status = x.Status }).OrderBy(x => x.StartDateTime).ToListAsync();
    }

    public Task<List<CourtMaintenanceSchedule>> MaintenanceAsync(int courtId, DateOnly date)
    {
        var from = VietnamTime.Utc(date.ToDateTime(TimeOnly.MinValue));
        var to = from.AddDays(1);
        return repository.Query<CourtMaintenanceSchedule>().AsNoTracking().Where(x => x.CourtId == courtId && (x.Status == "Scheduled" || x.Status == "InProgress") && x.StartDateTime < to && x.EndDateTime > from).ToListAsync();
    }
}
