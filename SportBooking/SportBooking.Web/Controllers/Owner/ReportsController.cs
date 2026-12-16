using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SportBooking.BLL;
using SportBooking.Models;
using SportBooking.BLL.Owner;
using SportBooking.ViewModels.Owner;

namespace SportBooking.Controllers.Owner;

public sealed class ReportsController(AppDbContext db, OwnerReports reports) : OwnerController(db)
{
    [HttpGet]
    public async Task<IActionResult> Dashboard(
        [FromRoute(Name = "id")] int facilityId, [FromQuery, Bind(Prefix = "")] ReportFilter filter,
        CancellationToken cancellationToken)
    {
        var page = await LoadDashboardAsync(facilityId, filter, cancellationToken);
        return page is null ? NotFound() : View(page);
    }

    [HttpGet]
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> DashboardSummary(
        [FromRoute(Name = "id")] int facilityId, [FromQuery, Bind(Prefix = "")] ReportFilter filter,
        CancellationToken cancellationToken)
    {
        var page = await LoadDashboardAsync(facilityId, filter, cancellationToken);
        if (page is null)
        {
            return NotFound();
        }
        return page.Summary is null ? BadRequest() : PartialView("_DashboardSummary", page);
    }

    private async Task<OwnerDashboardPage?> LoadDashboardAsync(
        int facilityId, ReportFilter filter, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var context = await LoadContextAsync(facilityId, filter, now, nameof(Dashboard), cancellationToken);
        if (context is null)
        {
            return null;
        }
        if (context.Scope is null)
        {
            return new OwnerDashboardPage(context.Header, null);
        }

        var financial = await reports.GetFinancialAsync(context.Scope, cancellationToken);
        var usage = await reports.GetUsageAsync(context.Scope, now, cancellationToken);
        return new OwnerDashboardPage(context.Header, new OwnerDashboardSummary(financial, usage));
    }

    [HttpGet]
    public async Task<IActionResult> Financial(
        [FromRoute(Name = "id")] int facilityId, [FromQuery, Bind(Prefix = "")] ReportFilter filter,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var context = await LoadContextAsync(facilityId, filter, now, nameof(Financial), cancellationToken);
        if (context is null)
        {
            return NotFound();
        }

        var report = context.Scope is null ? null : await reports.GetFinancialAsync(context.Scope, cancellationToken);
        return View(new FinancialReportPage(context.Header, report));
    }

    [HttpGet]
    public async Task<IActionResult> Usage(
        [FromRoute(Name = "id")] int facilityId, [FromQuery, Bind(Prefix = "")] ReportFilter filter,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var context = await LoadContextAsync(facilityId, filter, now, nameof(Usage), cancellationToken);
        if (context is null)
        {
            return NotFound();
        }

        var report = context.Scope is null ? null : await reports.GetUsageAsync(context.Scope, now, cancellationToken);
        return View(new UsageReportPage(context.Header, report));
    }

    private async Task<ReportContext?> LoadContextAsync(
        int facilityId, ReportFilter filter, DateTime now, string action, CancellationToken cancellationToken)
    {
        var facility = await OwnedFacilities.AsNoTracking().Where(item => item.FacilityId == facilityId)
            .Select(item => item.FacilityName)
            .SingleOrDefaultAsync(cancellationToken);
        if (facility is null)
        {
            return null;
        }

        var courts = await OwnedCourts(facilityId).AsNoTracking()
            .OrderBy(court => court.CourtCode).ThenBy(court => court.CourtId)
            .Select(court => new ReportCourt(court.CourtId, court.CourtName, court.CourtCode, court.CreatedAt))
            .ToListAsync(cancellationToken);
        if (filter.CourtId.HasValue && courts.All(court => court.CourtId != filter.CourtId))
        {
            return null;
        }

        if (!Request.Query.ContainsKey(nameof(filter.FromDate)) && !Request.Query.ContainsKey(nameof(filter.ToDate)))
        {
            var today = DateOnly.FromDateTime(VietnamTime.Local(now));
            filter.FromDate = new DateOnly(today.Year, today.Month, 1);
            filter.ToDate = today;
        }
        else
        {
            ValidatePeriod(filter);
        }

        var header = new ReportHeader(facilityId, facility, filter.CourtId,
            filter.FromDate, filter.ToDate, courts, action);
        var scope = ModelState.IsValid
            ? new ReportScope(OwnerId, facilityId, filter.CourtId, new ReportPeriod(filter.FromDate!.Value, filter.ToDate!.Value))
            : null;
        return new ReportContext(header, scope);
    }

    private void ValidatePeriod(ReportFilter filter)
    {
        if (filter.FromDate is null)
        {
            ModelState.Remove(nameof(filter.FromDate));
            ModelState.AddModelError(nameof(filter.FromDate), "Nhập ngày bắt đầu hợp lệ.");
        }
        if (filter.ToDate is null)
        {
            ModelState.Remove(nameof(filter.ToDate));
            ModelState.AddModelError(nameof(filter.ToDate), "Nhập ngày kết thúc hợp lệ.");
        }
        if (filter.FromDate > filter.ToDate)
        {
            ModelState.AddModelError(nameof(filter.ToDate), "Ngày kết thúc phải bằng hoặc sau ngày bắt đầu.");
        }
    }

    private sealed record ReportContext(ReportHeader Header, ReportScope? Scope);
}
