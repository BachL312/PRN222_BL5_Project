using System.Data;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.EntityFrameworkCore;
using SportBooking.Constants;
using SportBooking.Models;
using SportBooking.ViewModels.Owner;

namespace SportBooking.Controllers.Owner;

public sealed class ServicesController(AppDbContext db) : OwnerController(db)
{
    [HttpGet]
    public async Task<IActionResult> Index(
        [FromRoute(Name = "id")] int facilityId, [FromQuery] string? serviceType,
        [FromQuery(Name = "isActive")] string? activeFilter,
        CancellationToken cancellationToken)
    {
        var facility = await FindOwnedFacilityAsync(facilityId, cancellationToken);
        if (facility is null)
        {
            return NotFound();
        }
        if (serviceType is not null && !ServiceTypes.Labels.ContainsKey(serviceType))
        {
            ModelState.AddModelError(nameof(serviceType), "Chọn loại dịch vụ hợp lệ.");
        }
        bool? isActive = null;
        if (activeFilter is not null)
        {
            if (bool.TryParse(activeFilter, out var active))
            {
                isActive = active;
            }
            else
            {
                ModelState.AddModelError(nameof(ServiceListViewModel.IsActive), "Trạng thái dịch vụ không hợp lệ.");
            }
        }

        var query = OwnedServices(facilityId).AsNoTracking();
        if (serviceType is not null)
        {
            query = query.Where(service => service.ServiceType == serviceType);
        }
        if (isActive.HasValue)
        {
            query = query.Where(service => service.IsActive == isActive);
        }

        var services = ModelState.IsValid
            ? await query.OrderBy(service => service.ServiceCode).ThenBy(service => service.ServiceId)
                .Select(service => new ServiceListItem(service.ServiceId, service.ServiceCode, service.ServiceName,
                    service.ServiceType, service.Unit, service.UnitPrice, service.IsActive))
                .ToListAsync(cancellationToken)
            : [];
        return View(new ServiceListViewModel(facilityId, facility.FacilityName, serviceType, isActive, services));
    }

    [HttpGet]
    public Task<IActionResult> Create([FromRoute(Name = "id")] int facilityId, CancellationToken cancellationToken) =>
        EditFormAsync(facilityId, null, new ServiceInput { ServiceType = ServiceTypes.Sale, IsActive = true }, cancellationToken);

    [HttpGet]
    public Task<IActionResult> Edit(
        [FromQuery] int facilityId, [FromRoute(Name = "id")] int serviceId, CancellationToken cancellationToken) =>
        EditFormAsync(facilityId, serviceId, null, cancellationToken);

    [HttpPost]
    public Task<IActionResult> Create(
        [FromRoute(Name = "id")] int facilityId,
        [Bind(Prefix = nameof(ServiceEditViewModel.Input)), ValidateNever] ServiceInput input,
        CancellationToken cancellationToken) =>
        SaveAsync(facilityId, null, input, cancellationToken);

    [HttpPost]
    public Task<IActionResult> Edit(
        [FromQuery] int facilityId, [FromRoute(Name = "id")] int serviceId,
        [Bind(Prefix = nameof(ServiceEditViewModel.Input)), ValidateNever] ServiceInput input,
        CancellationToken cancellationToken) =>
        SaveAsync(facilityId, serviceId, input, cancellationToken);

    private async Task<IActionResult> SaveAsync(
        int facilityId, int? serviceId, ServiceInput input, CancellationToken cancellationToken)
    {
        input.Normalize();
        TryValidateModel(input, nameof(ServiceEditViewModel.Input));

        try
        {
            await using var transaction = await Db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellationToken);
            var facility = await FindOwnedFacilityAsync(facilityId, cancellationToken);
            if (facility is null)
            {
                return NotFound();
            }
            var service = serviceId is int id
                ? await OwnedServices(facilityId).SingleOrDefaultAsync(item => item.ServiceId == id, cancellationToken)
                : null;
            if (serviceId.HasValue && service is null)
            {
                return NotFound();
            }

            var before = service is null ? null : Snapshot(service);
            if (before is not null && input.Version != FormVersion(before))
            {
                ModelState.AddModelError(string.Empty, "Dịch vụ đã thay đổi. Mở lại trang sửa để xem dữ liệu mới.");
            }
            if (ModelState.IsValid)
            {
                if (!input.ServiceCode.All(char.IsAscii) && !await CanStoreCodeAsync(input.ServiceCode, cancellationToken))
                {
                    ModelState.AddModelError("Input.ServiceCode", "Mã dịch vụ chứa ký tự hoặc độ dài mà cơ sở dữ liệu không hỗ trợ.");
                }
                else if (await OwnedServices(facilityId).AnyAsync(
                    item => item.ServiceId != serviceId && item.ServiceCode == input.ServiceCode, cancellationToken))
                {
                    ModelState.AddModelError("Input.ServiceCode", "Mã dịch vụ đã được sử dụng trong cơ sở này.");
                }
            }
            if (!ModelState.IsValid)
            {
                return View(nameof(Edit), new ServiceEditViewModel(facilityId, facility.FacilityName, serviceId, input));
            }

            service ??= new Service { FacilityId = facilityId };
            service.ServiceCode = input.ServiceCode;
            service.ServiceName = input.ServiceName;
            service.ServiceType = input.ServiceType;
            service.Unit = input.Unit;
            service.UnitPrice = input.UnitPrice!.Value;
            service.Description = input.Description;
            service.ImageUrl = input.ImageUrl;
            service.IsActive = input.IsActive;

            if (before is null)
            {
                Db.Services.Add(service);
                await Db.SaveChangesAsync(cancellationToken);
                RecordAudit(facilityId, "CreateService", nameof(Service), service.ServiceId, null, Snapshot(service));
                await Db.SaveChangesAsync(cancellationToken);
            }
            else if (Db.ChangeTracker.HasChanges())
            {
                service.UpdatedAt = DateTime.UtcNow;
                RecordAudit(facilityId, "UpdateService", nameof(Service), service.ServiceId, before, Snapshot(service));
                await Db.SaveChangesAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            TempData["Success"] = before is null ? "Đã thêm dịch vụ." : "Đã lưu dịch vụ.";
            return RedirectToAction(nameof(Index), new { id = facilityId });
        }
        catch (Exception exception) when (IsConcurrentWrite(exception) || GetSqlErrorNumber(exception) is 2601 or 2627)
        {
            Db.ChangeTracker.Clear();
            if (await OwnedServices(facilityId).AnyAsync(
                item => item.ServiceId != serviceId && item.ServiceCode == input.ServiceCode, cancellationToken))
            {
                ModelState.AddModelError("Input.ServiceCode", "Mã dịch vụ đã được sử dụng trong cơ sở này.");
            }
            else
            {
                ModelState.AddModelError(string.Empty, "Danh mục dịch vụ vừa thay đổi. Kiểm tra thông tin và thử lại.");
            }
            return await EditFormAsync(facilityId, serviceId, input, cancellationToken);
        }
    }

    private async Task<IActionResult> EditFormAsync(
        int facilityId, int? serviceId, ServiceInput? input, CancellationToken cancellationToken)
    {
        var facility = await FindOwnedFacilityAsync(facilityId, cancellationToken);
        if (facility is null)
        {
            return NotFound();
        }
        if (serviceId is int id)
        {
            var service = await OwnedServices(facilityId).AsNoTracking()
                .SingleOrDefaultAsync(item => item.ServiceId == id, cancellationToken);
            if (service is null)
            {
                return NotFound();
            }
            input ??= ToInput(service);
        }

        return View(nameof(Edit), new ServiceEditViewModel(facilityId, facility.FacilityName, serviceId, input ?? new()));
    }

    private IQueryable<Service> OwnedServices(int facilityId) =>
        OwnedFacilities.Where(facility => facility.FacilityId == facilityId).SelectMany(facility => facility.Services);

    private static ServiceInput ToInput(Service service) => new()
    {
        ServiceCode = service.ServiceCode,
        ServiceName = service.ServiceName,
        ServiceType = service.ServiceType,
        Unit = service.Unit,
        UnitPrice = service.UnitPrice,
        Description = service.Description,
        ImageUrl = service.ImageUrl,
        IsActive = service.IsActive,
        Version = FormVersion(Snapshot(service))
    };

    private static string Snapshot(Service service) => JsonSerializer.Serialize(new
    {
        service.ServiceCode,
        service.ServiceName,
        service.ServiceType,
        service.Unit,
        service.UnitPrice,
        service.Description,
        ImageUrlHash = service.ImageUrl is null ? null : FormVersion(service.ImageUrl),
        service.IsActive
    });
}
