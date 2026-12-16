using System.Data;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.EntityFrameworkCore;
using SportBooking.Models;
using SportBooking.ViewModels.Owner;

namespace SportBooking.Controllers.Owner;

public sealed class PoliciesController(AppDbContext db) : OwnerController(db)
{
    [HttpGet]
    public Task<IActionResult> Edit([FromRoute(Name = "id")] int facilityId, CancellationToken cancellationToken) =>
        EditFormAsync(facilityId, null, cancellationToken);

    [HttpPost]
    public async Task<IActionResult> Edit(
        [FromRoute(Name = "id")] int facilityId,
        [Bind(Prefix = nameof(FacilityPolicyViewModel.Input)), ValidateNever] FacilityPolicyInput input,
        CancellationToken cancellationToken)
    {
        TryValidateModel(input, nameof(FacilityPolicyViewModel.Input));

        try
        {
            await using var transaction = await Db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellationToken);
            var facility = await FindOwnedFacilityAsync(facilityId, cancellationToken);
            if (facility is null)
            {
                return NotFound();
            }
            var policy = await OwnedPolicies(facilityId).SingleOrDefaultAsync(cancellationToken);
            var before = policy is null ? null : Snapshot(policy);
            if (input.Version != (before is null ? null : FormVersion(before)))
            {
                ModelState.AddModelError(string.Empty,
                    "Chính sách đã thay đổi. Mở lại trang để xem dữ liệu mới trước khi lưu.");
            }
            if (!ModelState.IsValid)
            {
                return View(new FacilityPolicyViewModel(facilityId, facility.FacilityName, policy is not null, input));
            }

            policy ??= new FacilityPolicy { FacilityId = facilityId };
            policy.SlotMinutes = input.SlotMinutes!.Value;
            policy.MinBookingMinutes = input.MinBookingMinutes!.Value;
            policy.MaxBookingMinutes = input.MaxBookingMinutes!.Value;
            policy.MaxAdvanceDays = input.MaxAdvanceDays!.Value;
            policy.DepositPercent = input.DepositPercent!.Value;
            policy.HoldMinutes = input.HoldMinutes!.Value;
            policy.VerificationMinutes = input.VerificationMinutes!.Value;
            policy.FreeCancelHours = input.FreeCancelHours!.Value;
            policy.PartialCancelHours = input.PartialCancelHours!.Value;
            policy.PartialRefundPercent = input.PartialRefundPercent!.Value;
            policy.EarlyCheckInMinutes = input.EarlyCheckInMinutes!.Value;
            policy.NoShowMinutes = input.NoShowMinutes!.Value;

            if (before is null)
            {
                Db.FacilityPolicies.Add(policy);
                await Db.SaveChangesAsync(cancellationToken);
                RecordAudit(facilityId, "CreatePolicy", nameof(FacilityPolicy), policy.PolicyId, null, Snapshot(policy));
                await Db.SaveChangesAsync(cancellationToken);
            }
            else if (Db.ChangeTracker.HasChanges())
            {
                policy.UpdatedAt = DateTime.UtcNow;
                RecordAudit(facilityId, "UpdatePolicy", nameof(FacilityPolicy), policy.PolicyId, before, Snapshot(policy));
                await Db.SaveChangesAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            TempData["Success"] = "Đã lưu chính sách đặt sân.";
            return RedirectToAction(nameof(Edit), new { id = facilityId });
        }
        catch (Exception exception) when (IsConcurrentWrite(exception) || GetSqlErrorNumber(exception) is 2601 or 2627)
        {
            Db.ChangeTracker.Clear();
            ModelState.AddModelError(string.Empty, "Chính sách vừa thay đổi. Mở lại trang để kiểm tra trước khi lưu.");
            return await EditFormAsync(facilityId, input, cancellationToken);
        }
    }

    private async Task<IActionResult> EditFormAsync(
        int facilityId, FacilityPolicyInput? input, CancellationToken cancellationToken)
    {
        var facility = await FindOwnedFacilityAsync(facilityId, cancellationToken);
        if (facility is null)
        {
            return NotFound();
        }

        var policy = await OwnedPolicies(facilityId).AsNoTracking().SingleOrDefaultAsync(cancellationToken);
        return View(nameof(Edit), new FacilityPolicyViewModel(facilityId, facility.FacilityName,
            policy is not null, input ?? ToInput(policy)));
    }

    private IQueryable<FacilityPolicy> OwnedPolicies(int facilityId)
    {
        var ownerId = OwnerId;
        return Db.FacilityPolicies.Where(policy => policy.FacilityId == facilityId &&
            policy.Facility.OwnerId == ownerId);
    }

    private static FacilityPolicyInput ToInput(FacilityPolicy? policy) => new()
    {
        SlotMinutes = policy?.SlotMinutes ?? 30,
        MinBookingMinutes = policy?.MinBookingMinutes ?? 60,
        MaxBookingMinutes = policy?.MaxBookingMinutes ?? 360,
        MaxAdvanceDays = policy?.MaxAdvanceDays ?? 30,
        DepositPercent = policy?.DepositPercent ?? 30m,
        HoldMinutes = policy?.HoldMinutes ?? 30,
        VerificationMinutes = policy?.VerificationMinutes ?? 30,
        FreeCancelHours = policy?.FreeCancelHours ?? 24,
        PartialCancelHours = policy?.PartialCancelHours ?? 6,
        PartialRefundPercent = policy?.PartialRefundPercent ?? 50m,
        EarlyCheckInMinutes = policy?.EarlyCheckInMinutes ?? 15,
        NoShowMinutes = policy?.NoShowMinutes ?? 30,
        Version = policy is null ? null : FormVersion(Snapshot(policy))
    };

    private static string Snapshot(FacilityPolicy policy) => JsonSerializer.Serialize(new
    {
        policy.SlotMinutes,
        policy.MinBookingMinutes,
        policy.MaxBookingMinutes,
        policy.MaxAdvanceDays,
        policy.DepositPercent,
        policy.HoldMinutes,
        policy.VerificationMinutes,
        policy.FreeCancelHours,
        policy.PartialCancelHours,
        policy.PartialRefundPercent,
        policy.EarlyCheckInMinutes,
        policy.NoShowMinutes
    });
}
