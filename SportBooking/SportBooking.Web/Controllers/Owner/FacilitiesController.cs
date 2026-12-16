using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using SportBooking.BLL;
using SportBooking.BLL.Owner;
using SportBooking.Models;

namespace SportBooking.Controllers.Owner;

public sealed class FacilitiesController(AppDbContext db, OwnerFacilityService facilities) : OwnerController(db)
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        View(await facilities.ListAsync(OwnerId, cancellationToken));

    [HttpGet]
    public async Task<IActionResult> Details([FromRoute(Name = "id")] int facilityId, CancellationToken cancellationToken)
    {
        var facility = await facilities.DetailsAsync(OwnerId, facilityId, cancellationToken);
        return facility is null ? NotFound() : View(facility);
    }

    [HttpPost]
    public async Task<IActionResult> UpdateProfile(
        [FromRoute(Name = "id")] int facilityId,
        [Bind(Prefix = nameof(FacilityDetails.Profile)), ValidateNever] FacilityProfileInput profile,
        CancellationToken cancellationToken)
    {
        profile.Normalize();
        TryValidateModel(profile, nameof(FacilityDetails.Profile));

        if (ModelState.IsValid)
        {
            try
            {
                return await facilities.UpdateAsync(OwnerId, facilityId, profile, cancellationToken)
                    ? Done(nameof(Details), "Đã lưu hồ sơ cơ sở.", new { id = facilityId })
                    : NotFound();
            }
            catch (Exception exception) when (IsConcurrentWrite(exception))
            {
                ModelState.AddModelError(string.Empty, "Hồ sơ vừa được cập nhật. Kiểm tra thông tin và lưu lại.");
            }
        }

        var facility = await facilities.DetailsAsync(OwnerId, facilityId, cancellationToken);
        return facility is null ? NotFound() : View(nameof(Details), facility with { Profile = profile });
    }

    [HttpPost]
    public Task<IActionResult> OpenSales([FromRoute(Name = "id")] int facilityId, CancellationToken cancellationToken) =>
        ChangeSalesStatusAsync(facilityId, true, cancellationToken);

    [HttpPost]
    public Task<IActionResult> CloseSales([FromRoute(Name = "id")] int facilityId, CancellationToken cancellationToken) =>
        ChangeSalesStatusAsync(facilityId, false, cancellationToken);

    private async Task<IActionResult> ChangeSalesStatusAsync(int facilityId, bool open, CancellationToken cancellationToken)
    {
        try
        {
            var result = await facilities.SalesAsync(OwnerId, facilityId, open, cancellationToken);
            if (!result.Found)
            {
                return NotFound();
            }

            if (result.Changed)
            {
                TempData["Success"] = open ? "Đã mở bán cơ sở." : "Đã ngừng mở bán cơ sở.";
            }
        }
        catch (BusinessException exception)
        {
            TempData["SalesError"] = exception.Message;
        }
        catch (Exception exception) when (IsConcurrentWrite(exception))
        {
            TempData["SalesError"] = "Dữ liệu vừa thay đổi. Kiểm tra trạng thái cơ sở và thử lại.";
        }

        return RedirectToAction(nameof(Details), new { id = facilityId });
    }
}
