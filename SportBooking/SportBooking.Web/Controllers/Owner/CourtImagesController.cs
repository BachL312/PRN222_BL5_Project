using System.Data;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.EntityFrameworkCore;
using SportBooking.Models;
using SportBooking.ViewModels.Owner;

namespace SportBooking.Controllers.Owner;

public sealed class CourtImagesController(AppDbContext db) : OwnerController(db)
{
    [HttpGet]
    public async Task<IActionResult> Index(
        [FromQuery] int facilityId, [FromRoute(Name = "id")] int courtId, CancellationToken cancellationToken)
    {
        var court = await FindCourtAsync(facilityId, courtId, cancellationToken);
        if (court is null)
        {
            return NotFound();
        }

        var images = await OwnedImages(facilityId, courtId).AsNoTracking()
            .OrderBy(image => image.DisplayOrder).ThenBy(image => image.ImageId)
            .Select(image => new CourtImageListItem(image.ImageId, image.ImageUrl, image.DisplayOrder, image.IsPrimary))
            .ToListAsync(cancellationToken);
        return View(new CourtImageListViewModel(court, images));
    }

    [HttpGet]
    public Task<IActionResult> Create(
        [FromQuery] int facilityId, [FromRoute(Name = "id")] int courtId, CancellationToken cancellationToken) =>
        EditFormAsync(facilityId, courtId, null, null, cancellationToken);

    [HttpGet]
    public Task<IActionResult> Edit(
        [FromQuery] int facilityId, [FromQuery] int courtId, [FromRoute(Name = "id")] int imageId,
        CancellationToken cancellationToken) =>
        EditFormAsync(facilityId, courtId, imageId, null, cancellationToken);

    [HttpPost]
    public Task<IActionResult> Create(
        [FromQuery] int facilityId, [FromRoute(Name = "id")] int courtId,
        [Bind(Prefix = nameof(CourtImageEditViewModel.Input)), ValidateNever] CourtImageInput input,
        CancellationToken cancellationToken) =>
        SaveAsync(facilityId, courtId, null, input, cancellationToken);

    [HttpPost]
    public Task<IActionResult> Edit(
        [FromQuery] int facilityId, [FromQuery] int courtId, [FromRoute(Name = "id")] int imageId,
        [Bind(Prefix = nameof(CourtImageEditViewModel.Input)), ValidateNever] CourtImageInput input,
        CancellationToken cancellationToken) =>
        SaveAsync(facilityId, courtId, imageId, input, cancellationToken);

    [HttpPost]
    public async Task<IActionResult> Delete(
        [FromQuery] int facilityId, [FromQuery] int courtId, [FromRoute(Name = "id")] int imageId,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var transaction = await Db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellationToken);
            var image = await OwnedImages(facilityId, courtId)
                .SingleOrDefaultAsync(item => item.ImageId == imageId, cancellationToken);
            if (image is null)
            {
                return NotFound();
            }

            RecordAudit(facilityId, "DeleteCourtImage", nameof(CourtImage), image.ImageId, Snapshot(image), null);
            Db.CourtImages.Remove(image);
            await Db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            TempData["Success"] = "Đã bỏ ảnh khỏi sân.";
        }
        catch (Exception exception) when (IsConcurrentWrite(exception))
        {
            TempData["ImageError"] = "Danh sách ảnh vừa thay đổi. Kiểm tra lại trước khi bỏ ảnh.";
        }

        return RedirectToAction(nameof(Index), new { id = courtId, facilityId });
    }

    private async Task<IActionResult> SaveAsync(
        int facilityId, int courtId, int? imageId, CourtImageInput input, CancellationToken cancellationToken)
    {
        input.ImageUrl = input.ImageUrl?.Trim() ?? string.Empty;
        TryValidateModel(input, nameof(CourtImageEditViewModel.Input));

        try
        {
            await using var transaction = await Db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellationToken);
            var court = await FindCourtAsync(facilityId, courtId, cancellationToken);
            if (court is null)
            {
                return NotFound();
            }

            var images = OwnedImages(facilityId, courtId);
            var image = imageId is int id
                ? await images.SingleOrDefaultAsync(item => item.ImageId == id, cancellationToken)
                : null;
            if (imageId.HasValue && image is null)
            {
                return NotFound();
            }

            var oldValues = image is null ? null : Snapshot(image);
            if (oldValues is not null && input.Version != FormVersion(oldValues))
            {
                ModelState.AddModelError(string.Empty, "Ảnh sân đã thay đổi. Mở lại trang sửa để xem dữ liệu mới.");
            }
            if (!ModelState.IsValid)
            {
                return View("Edit", new CourtImageEditViewModel(court, imageId, input));
            }

            if (input.IsPrimary)
            {
                var previousPrimary = await images.SingleOrDefaultAsync(
                    item => item.IsPrimary && item.ImageId != imageId, cancellationToken);
                if (previousPrimary is not null)
                {
                    var before = Snapshot(previousPrimary);
                    previousPrimary.IsPrimary = false;
                    RecordAudit(facilityId, "UpdateCourtImage", nameof(CourtImage), previousPrimary.ImageId,
                        before, Snapshot(previousPrimary));
                    // Clear the filtered unique index before promoting the new primary in this transaction.
                    await Db.SaveChangesAsync(cancellationToken);
                }
            }

            image ??= new CourtImage { CourtId = courtId };
            image.ImageUrl = input.ImageUrl;
            image.DisplayOrder = input.DisplayOrder!.Value;
            image.IsPrimary = input.IsPrimary;
            if (oldValues is null)
            {
                Db.CourtImages.Add(image);
                await Db.SaveChangesAsync(cancellationToken);
            }

            RecordAudit(facilityId, oldValues is null ? "CreateCourtImage" : "UpdateCourtImage",
                nameof(CourtImage), image.ImageId, oldValues, Snapshot(image));
            await Db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            TempData["Success"] = oldValues is null ? "Đã thêm ảnh sân." : "Đã lưu ảnh sân.";
            return RedirectToAction(nameof(Index), new { id = courtId, facilityId });
        }
        catch (Exception exception) when (IsConcurrentWrite(exception) ||
            GetSqlErrorNumber(exception) is 2601 or 2627)
        {
            Db.ChangeTracker.Clear();
            ModelState.AddModelError(string.Empty, "Danh sách ảnh vừa thay đổi. Kiểm tra lại ảnh chính và thử lại.");
            return await EditFormAsync(facilityId, courtId, imageId, input, cancellationToken);
        }
    }

    private async Task<IActionResult> EditFormAsync(
        int facilityId, int courtId, int? imageId, CourtImageInput? input, CancellationToken cancellationToken)
    {
        var court = await FindCourtAsync(facilityId, courtId, cancellationToken);
        if (court is null)
        {
            return NotFound();
        }

        if (imageId is int id)
        {
            var image = await OwnedImages(facilityId, courtId).AsNoTracking()
                .SingleOrDefaultAsync(item => item.ImageId == id, cancellationToken);
            if (image is null)
            {
                return NotFound();
            }

            input ??= new()
            {
                ImageUrl = image.ImageUrl,
                DisplayOrder = image.DisplayOrder,
                IsPrimary = image.IsPrimary,
                Version = FormVersion(Snapshot(image))
            };
        }

        return View("Edit", new CourtImageEditViewModel(court, imageId, input ?? new()));
    }

    private IQueryable<CourtImage> OwnedImages(int facilityId, int courtId) =>
        OwnedCourts(facilityId).Where(court => court.CourtId == courtId).SelectMany(court => court.CourtImages);

    private Task<CourtImageContext?> FindCourtAsync(int facilityId, int courtId, CancellationToken cancellationToken) =>
        OwnedCourts(facilityId).AsNoTracking().Where(court => court.CourtId == courtId)
            .Select(court => new CourtImageContext(court.FacilityId, court.Facility.FacilityName, court.CourtId, court.CourtName))
            .SingleOrDefaultAsync(cancellationToken);

    private static string Snapshot(CourtImage image) => JsonSerializer.Serialize(new
    {
        image.CourtId,
        ImageUrlHash = FormVersion(image.ImageUrl),
        image.DisplayOrder,
        image.IsPrimary
    });
}
