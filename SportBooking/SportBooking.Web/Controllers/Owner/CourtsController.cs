using System.Data;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.EntityFrameworkCore;
using SportBooking.BLL;
using SportBooking.Constants;
using SportBooking.Models;
using SportBooking.ViewModels.Owner;

namespace SportBooking.Controllers.Owner;

public sealed class CourtsController(AppDbContext db) : OwnerController(db)
{
    [HttpGet]
    public async Task<IActionResult> Index(
        [FromRoute(Name = "id")] int facilityId, [FromQuery] int? categoryId, [FromQuery] string? status,
        CancellationToken cancellationToken)
    {
        var facility = await FindOwnedFacilityAsync(facilityId, cancellationToken);
        if (facility is null)
        {
            return NotFound();
        }

        if (status is not null && !CourtStatus.Labels.ContainsKey(status))
        {
            ModelState.AddModelError(string.Empty, "Chọn trạng thái sân hợp lệ.");
        }

        var query = OwnedCourts(facilityId).AsNoTracking();
        if (categoryId is not null)
        {
            query = query.Where(court => court.CategoryId == categoryId);
        }
        if (status is not null)
        {
            query = query.Where(court => court.Status == status);
        }

        var courts = ModelState.IsValid
            ? await query.OrderBy(court => court.CourtCode).ThenBy(court => court.CourtId)
                .Select(court => new CourtListItem(court.CourtId, court.CourtCode, court.CourtName,
                    court.Category.CategoryName, court.BasePrice, court.Status,
                    new OperatingHours(court.OpeningTime ?? facility.OpeningTime, court.ClosingTime ?? facility.ClosingTime)))
                .ToListAsync(cancellationToken)
            : [];

        return View(new CourtListViewModel(facilityId, facility.FacilityName, categoryId, status,
            await GetCategoriesAsync(null, cancellationToken, includeInactive: true), courts));
    }

    [HttpGet]
    public Task<IActionResult> Create([FromRoute(Name = "id")] int facilityId, CancellationToken cancellationToken) =>
        EditFormAsync(facilityId, null, null, cancellationToken);

    [HttpGet]
    public Task<IActionResult> Edit(
        [FromQuery] int facilityId, [FromRoute(Name = "id")] int courtId, CancellationToken cancellationToken) =>
        EditFormAsync(facilityId, courtId, null, cancellationToken);

    [HttpPost]
    public Task<IActionResult> Create(
        [FromRoute(Name = "id")] int facilityId,
        [Bind(Prefix = nameof(CourtEditViewModel.Input)), ValidateNever] CourtEditInput input,
        CancellationToken cancellationToken) =>
        SaveAsync(facilityId, null, input, cancellationToken);

    [HttpPost]
    public Task<IActionResult> Edit(
        [FromQuery] int facilityId, [FromRoute(Name = "id")] int courtId,
        [Bind(Prefix = nameof(CourtEditViewModel.Input)), ValidateNever] CourtEditInput input,
        CancellationToken cancellationToken) =>
        SaveAsync(facilityId, courtId, input, cancellationToken);

    private async Task<IActionResult> SaveAsync(
        int facilityId, int? courtId, CourtEditInput input, CancellationToken cancellationToken)
    {
        input.Normalize();
        TryValidateModel(input, nameof(CourtEditViewModel.Input));

        try
        {
            await using var transaction = await Db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellationToken);
            var facility = await FindOwnedFacilityAsync(facilityId, cancellationToken);
            if (facility is null)
            {
                return NotFound();
            }

            var court = courtId is int id
                ? await OwnedCourts(facilityId).SingleOrDefaultAsync(item => item.CourtId == id, cancellationToken)
                : null;
            if (courtId.HasValue && court is null)
            {
                return NotFound();
            }

            var oldValues = court is null ? null : Snapshot(court);
            if (oldValues is not null && input.Version != FormVersion(oldValues))
            {
                ModelState.AddModelError(string.Empty, "Thông tin sân đã thay đổi. Mở lại trang sửa để xem dữ liệu mới.");
            }

            if (ModelState.IsValid)
            {
                await ValidateCourtAsync(facility, court, input, cancellationToken);
            }
            if (!ModelState.IsValid)
            {
                return await EditViewAsync(facility, court, input, cancellationToken);
            }

            court ??= new Court { FacilityId = facilityId };
            court.CourtCode = input.CourtCode;
            court.CourtName = input.CourtName;
            court.CategoryId = input.CategoryId!.Value;
            court.Description = input.Description;
            court.SurfaceType = input.SurfaceType;
            court.CourtSize = input.CourtSize;
            court.IsIndoor = input.IsIndoor;
            court.Capacity = input.Capacity;
            court.BasePrice = input.BasePrice!.Value;
            court.OpeningTime = input.OpeningTime;
            court.ClosingTime = input.ClosingTime;
            court.Status = input.Status;

            if (oldValues is null)
            {
                Db.Courts.Add(court);
                await Db.SaveChangesAsync(cancellationToken);
            }
            else
            {
                court.UpdatedAt = DateTime.UtcNow;
            }

            RecordAudit(facilityId, oldValues is null ? "CreateCourt" : "UpdateCourt",
                nameof(Court), court.CourtId, oldValues, Snapshot(court));
            await Db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            TempData["Success"] = oldValues is null ? "Đã thêm sân." : "Đã lưu thông tin sân.";
            return RedirectToAction(nameof(Edit), new { id = court.CourtId, facilityId });
        }
        catch (Exception exception) when (IsConcurrentWrite(exception) ||
            GetSqlErrorNumber(exception) is 2601 or 2627)
        {
            Db.ChangeTracker.Clear();
            if (IsConcurrentWrite(exception))
            {
                ModelState.AddModelError(string.Empty, "Dữ liệu sân vừa thay đổi. Kiểm tra thông tin và thử lại.");
            }
            else
            {
                ModelState.AddModelError("Input.CourtCode", "Mã sân đã được sử dụng trong cơ sở này.");
            }
            return await EditFormAsync(facilityId, courtId, input, cancellationToken);
        }
    }

    private async Task ValidateCourtAsync(
        Facility facility, Court? court, CourtEditInput input, CancellationToken cancellationToken)
    {
        if (input.CategoryId != court?.CategoryId && !await Db.SportCategories.AnyAsync(
            category => category.CategoryId == input.CategoryId && category.IsActive, cancellationToken))
        {
            ModelState.AddModelError("Input.CategoryId", "Chọn môn thể thao đang hoạt động.");
        }
        var courtId = court?.CourtId;
        if (!input.CourtCode.All(char.IsAscii) && !await CanStoreCodeAsync(input.CourtCode, cancellationToken))
        {
            ModelState.AddModelError("Input.CourtCode", "Mã sân chứa ký tự hoặc độ dài mà cơ sở dữ liệu không hỗ trợ.");
        }
        else if (await OwnedCourts(facility.FacilityId).AnyAsync(
            item => item.CourtId != courtId && item.CourtCode == input.CourtCode, cancellationToken))
        {
            ModelState.AddModelError("Input.CourtCode", "Mã sân đã được sử dụng trong cơ sở này.");
        }
        if (facility.Status == FacilityStatus.Active && court is { Status: CourtStatus.Active, BasePrice: > 0 }
            && input.Status != CourtStatus.Active
            && !await HasSellableCourtAsync(facility.FacilityId, cancellationToken, court.CourtId))
        {
            ModelState.AddModelError("Input.Status",
                "Đây là sân đang hoạt động cuối cùng có giá hợp lệ. Ngừng mở bán cơ sở trước khi đổi trạng thái sân.");
        }
    }

    private async Task<IActionResult> EditFormAsync(
        int facilityId, int? courtId, CourtEditInput? input, CancellationToken cancellationToken)
    {
        var facility = await FindOwnedFacilityAsync(facilityId, cancellationToken);
        if (facility is null)
        {
            return NotFound();
        }

        var court = courtId is int id
            ? await OwnedCourts(facilityId).AsNoTracking().SingleOrDefaultAsync(item => item.CourtId == id, cancellationToken)
            : null;
        if (courtId.HasValue && court is null)
        {
            return NotFound();
        }

        return await EditViewAsync(facility, court, input ?? (court is null ? new() : ToInput(court)), cancellationToken);
    }

    private async Task<IActionResult> EditViewAsync(
        Facility facility, Court? court, CourtEditInput input, CancellationToken cancellationToken) =>
        View("Edit", new CourtEditViewModel(facility.FacilityId, facility.FacilityName, court?.CourtId, input,
            await GetCategoriesAsync(court?.CategoryId, cancellationToken),
            new OperatingHours(facility.OpeningTime, facility.ClosingTime)));

    private Task<List<CourtCategoryOption>> GetCategoriesAsync(
        int? currentCategoryId, CancellationToken cancellationToken, bool includeInactive = false) =>
        Db.SportCategories.AsNoTracking()
            .Where(category => includeInactive || category.IsActive || category.CategoryId == currentCategoryId)
            .OrderBy(category => category.CategoryName)
            .Select(category => new CourtCategoryOption(category.CategoryId, category.CategoryName, category.IsActive))
            .ToListAsync(cancellationToken);

    private static CourtEditInput ToInput(Court court) => new()
    {
        CourtCode = court.CourtCode,
        CourtName = court.CourtName,
        CategoryId = court.CategoryId,
        Description = court.Description,
        SurfaceType = court.SurfaceType,
        CourtSize = court.CourtSize,
        IsIndoor = court.IsIndoor,
        Capacity = court.Capacity,
        BasePrice = court.BasePrice,
        OpeningTime = court.OpeningTime,
        ClosingTime = court.ClosingTime,
        Status = court.Status,
        Version = FormVersion(Snapshot(court))
    };

    private static string Snapshot(Court court) => JsonSerializer.Serialize(new
    {
        court.CourtCode,
        court.CourtName,
        court.CategoryId,
        court.Description,
        court.SurfaceType,
        court.CourtSize,
        court.IsIndoor,
        court.Capacity,
        court.BasePrice,
        court.OpeningTime,
        court.ClosingTime,
        court.Status
    });
}
