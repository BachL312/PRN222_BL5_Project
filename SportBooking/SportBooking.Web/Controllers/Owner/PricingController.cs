using System.Data;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.EntityFrameworkCore;
using SportBooking.Constants;
using SportBooking.BLL;
using SportBooking.Models;
using SportBooking.ViewModels.Owner;

namespace SportBooking.Controllers.Owner;

public sealed class PricingController(AppDbContext db) : OwnerController(db)
{
    [HttpGet]
    public async Task<IActionResult> Index(
        [FromRoute(Name = "id")] int facilityId, [FromQuery] int? courtId, [FromQuery] DateOnly? date,
        CancellationToken cancellationToken)
    {
        var facility = await FindOwnedFacilityAsync(facilityId, cancellationToken);
        if (facility is null)
        {
            return NotFound();
        }

        var courts = await GetCourtsAsync(facilityId, cancellationToken);
        var selectedCourt = courts.Find(court => court.CourtId == courtId);
        if (courtId.HasValue && selectedCourt is null)
        {
            return NotFound();
        }

        var query = OwnedRules(facilityId).AsNoTracking();
        if (selectedCourt is not null)
        {
            query = query.Where(rule => rule.CourtId == selectedCourt.CourtId);
        }

        var rules = await query.OrderBy(rule => rule.Court.CourtCode)
            .ThenByDescending(rule => rule.IsActive)
            .ThenByDescending(rule => rule.RuleType == PricingRuleType.SpecialDate)
            .ThenBy(rule => rule.SpecialDate).ThenBy(rule => rule.DayOfWeek).ThenBy(rule => rule.StartTime)
            .ThenBy(rule => rule.PricingRuleId)
            .Select(rule => new PricingRuleListItem(rule.PricingRuleId, rule.Court.CourtName, rule.RuleName,
                rule.RuleType, rule.DayOfWeek, rule.SpecialDate, rule.StartTime, rule.EndTime, rule.PricePerHour,
                rule.EffectiveFrom, rule.EffectiveTo, rule.IsActive))
            .ToListAsync(cancellationToken);

        IReadOnlyList<CourtRatePeriod> dailyRates = [];
        if (ModelState.IsValid && selectedCourt is not null && date is DateOnly day)
        {
            var previousDay = day == DateOnly.MinValue ? day : day.AddDays(-1);
            var applicable = await query.Where(rule => rule.IsActive && rule.EffectiveFrom <= day &&
                (rule.EffectiveTo == null || rule.EffectiveTo >= previousDay))
                .ToListAsync(cancellationToken);

            try
            {
                dailyRates = CourtPricing.GetDailyRates(day, selectedCourt.Hours, selectedCourt.BasePrice, applicable);
            }
            catch (BusinessException exception)
            {
                ModelState.AddModelError(string.Empty, exception.Message);
            }
        }

        return View(new PricingListViewModel(facilityId, facility.FacilityName, courtId, date, courts, rules, dailyRates));
    }

    [HttpGet]
    public Task<IActionResult> Create(
        [FromRoute(Name = "id")] int facilityId, [FromQuery] int? courtId, CancellationToken cancellationToken) =>
        EditFormAsync(facilityId, null, new PricingRuleInput
        {
            CourtId = courtId,
            IsActive = true,
            EffectiveFrom = DateOnly.FromDateTime(VietnamTime.Local(DateTime.UtcNow))
        }, cancellationToken);

    [HttpGet]
    public Task<IActionResult> Edit(
        [FromQuery] int facilityId, [FromRoute(Name = "id")] int pricingRuleId, CancellationToken cancellationToken) =>
        EditFormAsync(facilityId, pricingRuleId, null, cancellationToken);

    [HttpPost]
    public Task<IActionResult> Create(
        [FromRoute(Name = "id")] int facilityId,
        [Bind(Prefix = nameof(PricingEditViewModel.Input)), ValidateNever] PricingRuleInput input,
        CancellationToken cancellationToken) =>
        SaveAsync(facilityId, null, input, cancellationToken);

    [HttpPost]
    public Task<IActionResult> Edit(
        [FromQuery] int facilityId, [FromRoute(Name = "id")] int pricingRuleId,
        [Bind(Prefix = nameof(PricingEditViewModel.Input)), ValidateNever] PricingRuleInput input,
        CancellationToken cancellationToken) =>
        SaveAsync(facilityId, pricingRuleId, input, cancellationToken);

    private async Task<IActionResult> SaveAsync(
        int facilityId, int? pricingRuleId, PricingRuleInput input, CancellationToken cancellationToken)
    {
        input.RuleName = input.RuleName?.Trim() ?? string.Empty;
        input.RuleType = input.RuleType?.Trim() ?? string.Empty;
        if (input.RuleType == PricingRuleType.Weekly)
        {
            input.SpecialDate = null;
            ModelState.Remove("Input.SpecialDate");
        }
        if (input.RuleType == PricingRuleType.SpecialDate)
        {
            input.DayOfWeek = null;
            ModelState.Remove("Input.DayOfWeek");
        }
        TryValidateModel(input, nameof(PricingEditViewModel.Input));

        try
        {
            await using var transaction = await Db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellationToken);
            var facility = await FindOwnedFacilityAsync(facilityId, cancellationToken);
            if (facility is null)
            {
                return NotFound();
            }
            var rule = pricingRuleId is int id
                ? await OwnedRules(facilityId).SingleOrDefaultAsync(item => item.PricingRuleId == id, cancellationToken)
                : null;
            if (pricingRuleId.HasValue && rule is null)
            {
                return NotFound();
            }
            if (input.CourtId is int courtId && !await OwnedCourts(facilityId)
                .AnyAsync(court => court.CourtId == courtId, cancellationToken))
            {
                return NotFound();
            }
            if (rule is not null && input.CourtId is not null && input.CourtId != rule.CourtId)
            {
                ModelState.AddModelError("Input.CourtId", "Quy tắc giá gắn với sân đã chọn khi tạo.");
                input.CourtId = rule.CourtId;
            }

            var before = rule is null ? null : Snapshot(rule);
            if (before is not null && input.Version != FormVersion(before))
            {
                ModelState.AddModelError(string.Empty, "Quy tắc giá đã thay đổi. Mở lại trang sửa để xem dữ liệu mới.");
            }
            if (!ModelState.IsValid)
            {
                if (rule is not null)
                {
                    input.CourtId = rule.CourtId;
                }
                return await EditViewAsync(facility, pricingRuleId, input, cancellationToken);
            }

            rule ??= new CourtPricingRule { CourtId = input.CourtId!.Value };
            rule.RuleName = input.RuleName;
            rule.RuleType = input.RuleType;
            rule.DayOfWeek = input.DayOfWeek;
            rule.SpecialDate = input.SpecialDate;
            rule.StartTime = input.StartTime!.Value;
            rule.EndTime = input.EndTime!.Value;
            rule.PricePerHour = input.PricePerHour!.Value;
            rule.EffectiveFrom = input.EffectiveFrom!.Value;
            rule.EffectiveTo = input.EffectiveTo;
            rule.IsActive = input.IsActive;

            if (rule.IsActive && await FindConflictAsync(facilityId, rule, cancellationToken) is { } conflict)
            {
                var nextDay = conflict.EndTime < conflict.StartTime ? " hôm sau" : "";
                ModelState.AddModelError(string.Empty, $"Trùng quy tắc «{conflict.RuleName}» " +
                    $"trong khung {conflict.StartTime:HH:mm:ss}–{conflict.EndTime:HH:mm:ss}{nextDay}.");
                return await EditViewAsync(facility, pricingRuleId, input, cancellationToken);
            }

            if (before is null)
            {
                Db.CourtPricingRules.Add(rule);
                await Db.SaveChangesAsync(cancellationToken);
            }
            RecordAudit(facilityId, before is null ? "CreatePricingRule" : "UpdatePricingRule", nameof(CourtPricingRule),
                rule.PricingRuleId, before, Snapshot(rule));
            await Db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            TempData["Success"] = before is null ? "Đã thêm quy tắc giá." : "Đã lưu quy tắc giá.";
            return RedirectToAction(nameof(Index), new { id = facilityId, courtId = rule.CourtId });
        }
        catch (Exception exception) when (IsConcurrentWrite(exception))
        {
            Db.ChangeTracker.Clear();
            ModelState.AddModelError(string.Empty, "Quy tắc giá vừa thay đổi. Kiểm tra lịch áp dụng và thử lại.");
            return await EditFormAsync(facilityId, pricingRuleId, input, cancellationToken);
        }
    }

    private async Task<CourtPricingRule?> FindConflictAsync(
        int facilityId, CourtPricingRule input, CancellationToken cancellationToken)
    {
        var from = input.SpecialDate ?? input.EffectiveFrom;
        var to = input.SpecialDate ?? input.EffectiveTo ?? DateOnly.MaxValue;
        from = from > DateOnly.MinValue ? from.AddDays(-1) : from;
        to = to < DateOnly.MaxValue ? to.AddDays(1) : to;
        var candidates = await OwnedRules(facilityId).AsNoTracking()
            .Where(rule => rule.CourtId == input.CourtId && rule.PricingRuleId != input.PricingRuleId &&
                rule.IsActive && rule.RuleType == input.RuleType &&
                rule.EffectiveFrom <= to && (rule.EffectiveTo == null || rule.EffectiveTo >= from))
            .OrderBy(rule => rule.StartTime).ThenBy(rule => rule.PricingRuleId)
            .ToListAsync(cancellationToken);

        return candidates.Find(rule => CourtPricing.Overlaps(input, rule));
    }

    private async Task<IActionResult> EditFormAsync(
        int facilityId, int? pricingRuleId, PricingRuleInput? input, CancellationToken cancellationToken)
    {
        var facility = await FindOwnedFacilityAsync(facilityId, cancellationToken);
        if (facility is null)
        {
            return NotFound();
        }
        if (pricingRuleId is int id)
        {
            var rule = await OwnedRules(facilityId).AsNoTracking()
                .SingleOrDefaultAsync(item => item.PricingRuleId == id, cancellationToken);
            if (rule is null)
            {
                return NotFound();
            }
            input ??= ToInput(rule);
        }

        return await EditViewAsync(facility, pricingRuleId, input ?? new PricingRuleInput(), cancellationToken);
    }

    private async Task<IActionResult> EditViewAsync(
        Facility facility, int? pricingRuleId, PricingRuleInput input, CancellationToken cancellationToken)
    {
        var courts = await GetCourtsAsync(facility.FacilityId, cancellationToken);
        if (input.CourtId.HasValue && courts.All(court => court.CourtId != input.CourtId))
        {
            return NotFound();
        }
        return View("Edit", new PricingEditViewModel(facility.FacilityId, facility.FacilityName, pricingRuleId, input, courts));
    }

    private Task<List<PricingCourtOption>> GetCourtsAsync(int facilityId, CancellationToken cancellationToken) =>
        OwnedCourts(facilityId).AsNoTracking().OrderBy(court => court.CourtCode).ThenBy(court => court.CourtId)
            .Select(court => new PricingCourtOption(court.CourtId, court.CourtCode + " · " + court.CourtName, court.BasePrice,
                new OperatingHours(court.OpeningTime ?? court.Facility.OpeningTime, court.ClosingTime ?? court.Facility.ClosingTime)))
            .ToListAsync(cancellationToken);

    private IQueryable<CourtPricingRule> OwnedRules(int facilityId) =>
        OwnedCourts(facilityId).SelectMany(court => court.CourtPricingRules);

    private static PricingRuleInput ToInput(CourtPricingRule rule) => new()
    {
        CourtId = rule.CourtId,
        RuleName = rule.RuleName,
        RuleType = rule.RuleType,
        DayOfWeek = rule.DayOfWeek,
        SpecialDate = rule.SpecialDate,
        StartTime = rule.StartTime,
        EndTime = rule.EndTime,
        PricePerHour = rule.PricePerHour,
        EffectiveFrom = rule.EffectiveFrom,
        EffectiveTo = rule.EffectiveTo,
        IsActive = rule.IsActive,
        Version = FormVersion(Snapshot(rule))
    };

    private static string Snapshot(CourtPricingRule rule) => JsonSerializer.Serialize(new
    {
        rule.CourtId,
        rule.RuleName,
        rule.RuleType,
        rule.DayOfWeek,
        rule.SpecialDate,
        rule.StartTime,
        rule.EndTime,
        rule.PricePerHour,
        rule.EffectiveFrom,
        rule.EffectiveTo,
        rule.IsActive
    });
}
