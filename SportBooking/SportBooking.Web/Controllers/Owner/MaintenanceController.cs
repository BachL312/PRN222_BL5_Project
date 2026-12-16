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

public sealed class MaintenanceController(AppDbContext db) : OwnerController(db)
{
    [HttpGet]
    public async Task<IActionResult> Index(
        [FromRoute(Name = "id")] int facilityId, [FromQuery] int? courtId,
        [FromQuery] DateOnly? fromDate, [FromQuery] DateOnly? toDate, CancellationToken cancellationToken)
    {
        var facility = await FindOwnedFacilityAsync(facilityId, cancellationToken);
        if (facility is null)
        {
            return NotFound();
        }

        var courts = await GetCourtsAsync(facilityId, cancellationToken);
        if (courtId.HasValue && courts.All(court => court.CourtId != courtId))
        {
            return NotFound();
        }
        if (fromDate > toDate)
        {
            ModelState.AddModelError(nameof(toDate), "Đến ngày phải bằng hoặc sau từ ngày.");
        }

        var query = OwnedSchedules(facilityId).AsNoTracking();
        if (courtId is int selectedCourtId)
        {
            query = query.Where(schedule => schedule.CourtId == selectedCourtId);
        }
        if (fromDate is DateOnly firstDay && firstDay > DateOnly.MinValue)
        {
            var start = VietnamTime.Utc(firstDay.ToDateTime(TimeOnly.MinValue));
            query = query.Where(schedule => schedule.EndDateTime > start);
        }
        if (toDate is DateOnly lastDay && lastDay < DateOnly.MaxValue)
        {
            var end = VietnamTime.Utc(lastDay.AddDays(1).ToDateTime(TimeOnly.MinValue));
            query = query.Where(schedule => schedule.StartDateTime < end);
        }

        var schedules = ModelState.IsValid
            ? await query.OrderBy(schedule => schedule.StartDateTime).ThenBy(schedule => schedule.MaintenanceId)
                .Select(schedule => new MaintenanceListItem(schedule.MaintenanceId, schedule.Court.CourtName,
                    schedule.StartDateTime, schedule.EndDateTime, schedule.Reason, schedule.Status))
                .ToListAsync(cancellationToken)
            : [];

        return View(new MaintenanceListViewModel(facilityId, facility.FacilityName, courtId, fromDate, toDate,
            courts, schedules));
    }

    [HttpGet]
    public Task<IActionResult> Create(
        [FromRoute(Name = "id")] int facilityId, [FromQuery] int? courtId, CancellationToken cancellationToken) =>
        EditFormAsync(facilityId, null, new MaintenanceInput { CourtId = courtId }, cancellationToken);

    [HttpGet]
    public Task<IActionResult> Edit(
        [FromQuery] int facilityId, [FromRoute(Name = "id")] int maintenanceId, CancellationToken cancellationToken) =>
        EditFormAsync(facilityId, maintenanceId, null, cancellationToken);

    [HttpPost]
    public Task<IActionResult> Create(
        [FromRoute(Name = "id")] int facilityId,
        [Bind(Prefix = nameof(MaintenanceEditViewModel.Input)), ValidateNever] MaintenanceInput input,
        CancellationToken cancellationToken) =>
        SaveAsync(facilityId, null, input, cancellationToken);

    [HttpPost]
    public Task<IActionResult> Edit(
        [FromQuery] int facilityId, [FromRoute(Name = "id")] int maintenanceId,
        [Bind(Prefix = nameof(MaintenanceEditViewModel.Input)), ValidateNever] MaintenanceInput input,
        CancellationToken cancellationToken) =>
        SaveAsync(facilityId, maintenanceId, input, cancellationToken);

    [HttpPost]
    public async Task<IActionResult> Cancel(
        [FromQuery] int facilityId, [FromRoute(Name = "id")] int maintenanceId,
        [FromForm] string? version, CancellationToken cancellationToken)
    {
        try
        {
            await using var transaction = await Db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellationToken);
            var schedule = await OwnedSchedules(facilityId)
                .SingleOrDefaultAsync(item => item.MaintenanceId == maintenanceId, cancellationToken);
            if (schedule is null)
            {
                return NotFound();
            }
            if (schedule.Status != MaintenanceStatus.Scheduled)
            {
                return ScheduleError(facilityId, "Chỉ có thể hủy lịch đang ở trạng thái Đã lên lịch.");
            }

            var before = Snapshot(schedule);
            if (version != FormVersion(before))
            {
                TempData["MaintenanceError"] = "Lịch đã thay đổi. Kiểm tra lại thông tin trước khi hủy.";
                return RedirectToAction(nameof(Edit), new { id = maintenanceId, facilityId });
            }

            schedule.Status = MaintenanceStatus.Cancelled;
            RecordAudit(facilityId, "CancelMaintenance", nameof(CourtMaintenanceSchedule), maintenanceId,
                before, Snapshot(schedule));
            await Db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            TempData["Success"] = "Đã hủy lịch bảo trì.";
            return RedirectToAction(nameof(Index), new { id = facilityId, courtId = schedule.CourtId });
        }
        catch (Exception exception) when (IsConcurrentWrite(exception))
        {
            return ScheduleError(facilityId, "Lịch vừa thay đổi. Kiểm tra lại trước khi hủy.");
        }
    }

    private async Task<IActionResult> SaveAsync(
        int facilityId, int? maintenanceId, MaintenanceInput input, CancellationToken cancellationToken)
    {
        input.Reason = input.Reason?.Trim() ?? string.Empty;
        TryValidateModel(input, nameof(MaintenanceEditViewModel.Input));
        var start = ValidateLocalTime(input.StartsAt, "Input.StartsAt");
        var end = ValidateLocalTime(input.EndsAt, "Input.EndsAt");
        if (start >= end)
        {
            ModelState.AddModelError("Input.EndsAt", "Thời gian kết thúc phải sau thời gian bắt đầu.");
        }

        try
        {
            await using var transaction = await Db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellationToken);
            var facility = await FindOwnedFacilityAsync(facilityId, cancellationToken);
            if (facility is null)
            {
                return NotFound();
            }

            var schedule = maintenanceId is int id
                ? await OwnedSchedules(facilityId).SingleOrDefaultAsync(item => item.MaintenanceId == id, cancellationToken)
                : null;
            if (maintenanceId.HasValue && schedule is null)
            {
                return NotFound();
            }
            if (input.CourtId is int courtId && !await OwnedCourts(facilityId)
                .AnyAsync(court => court.CourtId == courtId, cancellationToken))
            {
                return NotFound();
            }
            if (schedule is not null && schedule.Status != MaintenanceStatus.Scheduled)
            {
                return ScheduleError(facilityId, "Chỉ có thể sửa lịch đang ở trạng thái Đã lên lịch.");
            }

            var before = schedule is null ? null : Snapshot(schedule);
            if (before is not null && input.Version != FormVersion(before))
            {
                ModelState.AddModelError(string.Empty, "Lịch bảo trì đã thay đổi. Mở lại trang sửa để xem dữ liệu mới.");
            }

            if (ModelState.IsValid)
            {
                var conflict = await FindConflictAsync(facilityId, input.CourtId!.Value, maintenanceId,
                    start!.Value, end!.Value, cancellationToken);
                if (conflict is not null)
                {
                    ModelState.AddModelError("Input.StartsAt",
                        $"Trùng {conflict.Label} từ {VietnamTime.Local(conflict.Start):dd/MM/yyyy HH:mm:ss} " +
                        $"đến {VietnamTime.Local(conflict.End):dd/MM/yyyy HH:mm:ss} (giờ Việt Nam).");
                }
            }
            if (!ModelState.IsValid)
            {
                return await EditViewAsync(facility, maintenanceId, input, cancellationToken);
            }

            schedule ??= new CourtMaintenanceSchedule { CreatedBy = OwnerId, Status = MaintenanceStatus.Scheduled };
            schedule.CourtId = input.CourtId!.Value;
            schedule.StartDateTime = start!.Value;
            schedule.EndDateTime = end!.Value;
            schedule.Reason = input.Reason;
            if (before is null)
            {
                Db.CourtMaintenanceSchedules.Add(schedule);
                await Db.SaveChangesAsync(cancellationToken);
            }

            RecordAudit(facilityId, before is null ? "CreateMaintenance" : "UpdateMaintenance",
                nameof(CourtMaintenanceSchedule), schedule.MaintenanceId, before, Snapshot(schedule));
            await Db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            TempData["Success"] = before is null ? "Đã thêm lịch bảo trì." : "Đã lưu lịch bảo trì.";
            return RedirectToAction(nameof(Index), new { id = facilityId, courtId = schedule.CourtId });
        }
        catch (Exception exception) when (IsConcurrentWrite(exception))
        {
            Db.ChangeTracker.Clear();
            ModelState.AddModelError(string.Empty, "Lịch sân vừa thay đổi. Kiểm tra khung giờ và thử lại.");
            return await EditFormAsync(facilityId, maintenanceId, input, cancellationToken);
        }
    }

    private async Task<TimeConflict?> FindConflictAsync(
        int facilityId, int courtId, int? maintenanceId, DateTime start, DateTime end, CancellationToken cancellationToken)
    {
        var maintenance = await OwnedSchedules(facilityId).AsNoTracking()
            .Where(schedule => schedule.CourtId == courtId && schedule.MaintenanceId != maintenanceId &&
                (schedule.Status == MaintenanceStatus.Scheduled || schedule.Status == MaintenanceStatus.InProgress) &&
                schedule.StartDateTime < end && schedule.EndDateTime > start)
            .OrderBy(schedule => schedule.StartDateTime)
            .Select(schedule => new TimeConflict(schedule.StartDateTime, schedule.EndDateTime, "lịch bảo trì"))
            .FirstOrDefaultAsync(cancellationToken);
        if (maintenance is not null)
        {
            return maintenance;
        }

        var now = DateTime.UtcNow;
        return await OwnedCourts(facilityId).AsNoTracking().Where(court => court.CourtId == courtId)
            .SelectMany(court => court.Bookings)
            .Where(booking => booking.FacilityId == facilityId &&
                booking.StartDateTime < end && booking.EndDateTime > start &&
                (booking.Status == "Confirmed" || booking.Status == "CheckedIn" ||
                    ((booking.Status == "PendingDeposit" || booking.Status == "PendingVerification") &&
                        booking.HoldExpiresAt > now)))
            .OrderBy(booking => booking.StartDateTime)
            .Select(booking => new TimeConflict(booking.StartDateTime, booking.EndDateTime, "đơn đặt sân"))
            .FirstOrDefaultAsync(cancellationToken);
    }

    private async Task<IActionResult> EditFormAsync(
        int facilityId, int? maintenanceId, MaintenanceInput? input, CancellationToken cancellationToken)
    {
        var facility = await FindOwnedFacilityAsync(facilityId, cancellationToken);
        if (facility is null)
        {
            return NotFound();
        }

        if (maintenanceId is int id)
        {
            var schedule = await OwnedSchedules(facilityId).AsNoTracking()
                .SingleOrDefaultAsync(item => item.MaintenanceId == id, cancellationToken);
            if (schedule is null)
            {
                return NotFound();
            }
            if (schedule.Status != MaintenanceStatus.Scheduled)
            {
                return ScheduleError(facilityId, "Chỉ có thể sửa lịch đang ở trạng thái Đã lên lịch.");
            }

            input ??= new MaintenanceInput
            {
                CourtId = schedule.CourtId,
                StartsAt = MaintenanceInput.FormatInput(schedule.StartDateTime),
                EndsAt = MaintenanceInput.FormatInput(schedule.EndDateTime),
                Reason = schedule.Reason,
                Version = FormVersion(Snapshot(schedule))
            };
        }

        return await EditViewAsync(facility, maintenanceId, input ?? new MaintenanceInput(), cancellationToken);
    }

    private async Task<IActionResult> EditViewAsync(
        Facility facility, int? maintenanceId, MaintenanceInput input, CancellationToken cancellationToken)
    {
        var courts = await GetCourtsAsync(facility.FacilityId, cancellationToken);
        if (input.CourtId.HasValue && courts.All(court => court.CourtId != input.CourtId))
        {
            return NotFound();
        }
        return View("Edit", new MaintenanceEditViewModel(facility.FacilityId, facility.FacilityName,
            maintenanceId, input, courts));
    }

    private IActionResult ScheduleError(int facilityId, string message)
    {
        TempData["MaintenanceError"] = message;
        return RedirectToAction(nameof(Index), new { id = facilityId });
    }

    private IQueryable<CourtMaintenanceSchedule> OwnedSchedules(int facilityId) =>
        OwnedCourts(facilityId).SelectMany(court => court.CourtMaintenanceSchedules);

    private Task<List<MaintenanceCourtOption>> GetCourtsAsync(int facilityId, CancellationToken cancellationToken) =>
        OwnedCourts(facilityId).AsNoTracking().OrderBy(court => court.CourtCode).ThenBy(court => court.CourtId)
            .Select(court => new MaintenanceCourtOption(court.CourtId, court.CourtCode + " · " + court.CourtName))
            .ToListAsync(cancellationToken);

    private DateTime? ValidateLocalTime(string? value, string field)
    {
        var utc = MaintenanceInput.ParseUtc(value);
        if (utc is null && !string.IsNullOrWhiteSpace(value))
        {
            ModelState.AddModelError(field, "Nhập ngày và giờ hợp lệ theo giờ Việt Nam.");
        }
        return utc;
    }

    private static string Snapshot(CourtMaintenanceSchedule schedule) => JsonSerializer.Serialize(new
    {
        schedule.CourtId,
        StartsAtUtc = DateTime.SpecifyKind(schedule.StartDateTime, DateTimeKind.Utc),
        EndsAtUtc = DateTime.SpecifyKind(schedule.EndDateTime, DateTimeKind.Utc),
        schedule.Reason,
        schedule.Status
    });

    private sealed record TimeConflict(DateTime Start, DateTime End, string Label);
}
