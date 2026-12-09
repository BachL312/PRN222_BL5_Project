using System.Data;
using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SportBooking.Areas.Owner.ViewModels;
using SportBooking.Models;

namespace SportBooking.Areas.Owner.Controllers;

public sealed class FacilitiesController(AppDbContext db) : OwnerController(db)
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var facilities = await OwnedFacilities.AsNoTracking()
            .OrderBy(facility => facility.FacilityName)
            .ThenBy(facility => facility.FacilityId)
            .Select(facility => new FacilityListItemViewModel(
                facility.FacilityId, facility.FacilityCode, facility.FacilityName,
                facility.Address, facility.Ward, facility.Province, facility.Status))
            .ToListAsync(cancellationToken);

        return View(facilities);
    }

    [HttpGet]
    public async Task<IActionResult> Details([FromRoute] int facilityId, CancellationToken cancellationToken)
    {
        var facility = await FindOwnedFacilityAsync(facilityId, cancellationToken);
        if (facility is null)
        {
            return NotFound();
        }

        return View(await BuildDetailsAsync(facility, ToProfile(facility), cancellationToken));
    }

    [HttpPost]
    public async Task<IActionResult> UpdateProfile(
        [FromRoute] int facilityId,
        [Bind(Prefix = nameof(FacilityDetailsViewModel.Profile)), ValidateNever] FacilityProfileViewModel profile,
        CancellationToken cancellationToken)
    {
        profile.Normalize();
        TryValidateModel(profile, nameof(FacilityDetailsViewModel.Profile));

        try
        {
            await using var transaction = await Db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellationToken);
            var facility = await OwnedFacilities.SingleOrDefaultAsync(
                item => item.FacilityId == facilityId, cancellationToken);
            if (facility is null)
            {
                return NotFound();
            }

            if (!ModelState.IsValid)
            {
                return View(nameof(Details), await BuildDetailsAsync(facility, profile, cancellationToken));
            }

            var oldValues = ProfileSnapshot(facility);
            facility.FacilityName = profile.FacilityName;
            facility.Description = profile.Description;
            facility.Address = profile.Address;
            facility.Province = profile.Province;
            facility.Ward = profile.Ward;
            facility.PhoneNumber = profile.PhoneNumber;
            facility.Email = profile.Email;
            facility.OpeningTime = profile.OpeningTime!.Value;
            facility.ClosingTime = profile.ClosingTime!.Value;
            facility.CoverImageUrl = profile.CoverImageUrl;
            facility.BankName = profile.BankName;
            facility.BankAccountNumber = profile.BankAccountNumber;
            facility.BankAccountName = profile.BankAccountName;

            if (Db.ChangeTracker.HasChanges())
            {
                facility.UpdatedAt = DateTime.UtcNow;
                RecordAudit(facility, "UpdateProfile", oldValues, ProfileSnapshot(facility));
                await Db.SaveChangesAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            TempData["Success"] = "Đã lưu hồ sơ cơ sở.";
            return RedirectToAction(nameof(Details), new { facilityId });
        }
        catch (Exception exception) when (IsConcurrentWrite(exception))
        {
            Db.ChangeTracker.Clear();
            var facility = await FindOwnedFacilityAsync(facilityId, cancellationToken);
            if (facility is null)
            {
                return NotFound();
            }

            ModelState.AddModelError(string.Empty, "Hồ sơ vừa được cập nhật. Kiểm tra thông tin và lưu lại.");
            return View(nameof(Details), await BuildDetailsAsync(facility, profile, cancellationToken));
        }
    }

    [HttpPost]
    public Task<IActionResult> OpenSales([FromRoute] int facilityId, CancellationToken cancellationToken) =>
        ChangeSalesStatusAsync(facilityId, FacilityStatus.Active, cancellationToken);

    [HttpPost]
    public Task<IActionResult> CloseSales([FromRoute] int facilityId, CancellationToken cancellationToken) =>
        ChangeSalesStatusAsync(facilityId, FacilityStatus.Inactive, cancellationToken);

    private async Task<IActionResult> ChangeSalesStatusAsync(
        int facilityId, string targetStatus, CancellationToken cancellationToken)
    {
        var opening = targetStatus == FacilityStatus.Active;
        try
        {
            await using var transaction = await Db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellationToken);
            var facility = await OwnedFacilities.SingleOrDefaultAsync(
                item => item.FacilityId == facilityId, cancellationToken);
            if (facility is null)
            {
                return NotFound();
            }

            if (facility.Status == targetStatus)
            {
                return RedirectToAction(nameof(Details), new { facilityId });
            }

            if (facility.Status == FacilityStatus.Suspended)
            {
                return SalesError(facilityId, "Cơ sở đang bị đình chỉ. Chỉ quản trị viên có quyền khôi phục.");
            }

            var allowed = opening
                ? facility.Status is FacilityStatus.Approved or FacilityStatus.Inactive
                : facility.Status == FacilityStatus.Active;
            if (!allowed)
            {
                return SalesError(facilityId, "Trạng thái hiện tại của cơ sở không cho phép thao tác này.");
            }

            if (opening && !await HasSellableCourtAsync(facilityId, cancellationToken))
            {
                return SalesError(facilityId, "Cơ sở cần có ít nhất một sân đang hoạt động với giá cơ bản lớn hơn 0.");
            }

            var oldStatus = facility.Status;
            facility.Status = targetStatus;
            facility.UpdatedAt = DateTime.UtcNow;
            RecordAudit(facility, opening ? "OpenSales" : "CloseSales",
                JsonSerializer.Serialize(new { Status = oldStatus }),
                JsonSerializer.Serialize(new { Status = targetStatus }));
            await Db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            TempData["Success"] = opening ? "Đã mở bán cơ sở." : "Đã ngừng mở bán cơ sở.";
            return RedirectToAction(nameof(Details), new { facilityId });
        }
        catch (Exception exception) when (IsConcurrentWrite(exception))
        {
            return SalesError(facilityId, "Dữ liệu vừa thay đổi. Kiểm tra trạng thái cơ sở và thử lại.");
        }
    }

    private IActionResult SalesError(int facilityId, string message)
    {
        TempData["SalesError"] = message;
        return RedirectToAction(nameof(Details), new { facilityId });
    }

    private Task<Facility?> FindOwnedFacilityAsync(int facilityId, CancellationToken cancellationToken) =>
        OwnedFacilities.AsNoTracking().SingleOrDefaultAsync(item => item.FacilityId == facilityId, cancellationToken);

    private Task<bool> HasSellableCourtAsync(int facilityId, CancellationToken cancellationToken) =>
        Db.Courts.AnyAsync(court => court.FacilityId == facilityId && court.Status == "Active" &&
            court.BasePrice > 0, cancellationToken);

    private async Task<FacilityDetailsViewModel> BuildDetailsAsync(
        Facility facility, FacilityProfileViewModel profile, CancellationToken cancellationToken) =>
        new(facility.FacilityId, facility.FacilityCode, facility.FacilityName, facility.Status,
            facility.SuspensionReason,
            FacilityProfileViewModel.IsWebUrl(facility.CoverImageUrl) ? facility.CoverImageUrl : null,
            await HasSellableCourtAsync(facility.FacilityId, cancellationToken), profile);

    private static FacilityProfileViewModel ToProfile(Facility facility) => new()
    {
        FacilityName = facility.FacilityName,
        Description = facility.Description,
        Address = facility.Address,
        Province = facility.Province,
        Ward = facility.Ward,
        PhoneNumber = facility.PhoneNumber,
        Email = facility.Email,
        OpeningTime = facility.OpeningTime,
        ClosingTime = facility.ClosingTime,
        CoverImageUrl = facility.CoverImageUrl,
        BankName = facility.BankName,
        BankAccountNumber = facility.BankAccountNumber,
        BankAccountName = facility.BankAccountName
    };

    private void RecordAudit(Facility facility, string action, string oldValues, string newValues) =>
        Db.AuditLogs.Add(new AuditLog
        {
            UserId = OwnerId,
            FacilityId = facility.FacilityId,
            Action = action,
            EntityName = nameof(Facility),
            EntityId = facility.FacilityId.ToString(CultureInfo.InvariantCulture),
            OldValues = oldValues,
            NewValues = newValues
        });

    private static string ProfileSnapshot(Facility facility) => JsonSerializer.Serialize(new
    {
        facility.FacilityName,
        facility.Address,
        facility.Province,
        facility.Ward,
        facility.OpeningTime,
        facility.ClosingTime,
        HasCoverImage = facility.CoverImageUrl is not null,
        HasBankDetails = facility.BankName is not null
    });

    private static bool IsConcurrentWrite(Exception exception) =>
        exception is DbUpdateConcurrencyException ||
        (exception is DbUpdateException ? exception.InnerException : exception) is SqlException { Number: 1205 };
}
