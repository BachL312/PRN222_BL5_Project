using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SportBooking.BLL.Owner;
using SportBooking.Constants;
using SportBooking.DAL;
using SportBooking.Helpers;
using SportBooking.Models;

namespace SportBooking.BLL;

public sealed class OwnerFacilityService(Repository repository, AccessService access)
{
    public Task<bool> OwnsAsync(int actor, int id, CancellationToken cancellationToken) =>
        OwnedFacilities(actor).AnyAsync(facility => facility.FacilityId == id, cancellationToken);

    public Task<List<FacilityListItem>> ListAsync(int actor, CancellationToken cancellationToken) =>
        OwnedFacilities(actor).AsNoTracking()
            .OrderBy(facility => facility.FacilityName).ThenBy(facility => facility.FacilityId)
            .Select(facility => new FacilityListItem(facility.FacilityId, facility.FacilityCode,
                facility.FacilityName, facility.Address, facility.Ward, facility.Province, facility.Status))
            .ToListAsync(cancellationToken);

    public async Task<FacilityDetails?> DetailsAsync(int actor, int id, CancellationToken cancellationToken)
    {
        var facility = await OwnedFacilities(actor).AsNoTracking()
            .SingleOrDefaultAsync(item => item.FacilityId == id, cancellationToken);
        if (facility is null)
        {
            return null;
        }

        return new(facility.FacilityId, facility.FacilityCode, facility.FacilityName, facility.Status,
            facility.SuspensionReason, WebImageUrl.IsSupported(facility.CoverImageUrl) ? facility.CoverImageUrl : null,
            await HasSellableCourtAsync(id, cancellationToken),
            new()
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
                BankAccountName = facility.BankAccountName,
                BankAccountNumber = facility.BankAccountNumber
            });
    }

    public async Task<bool> UpdateAsync(int actor, int id, FacilityProfileInput input, CancellationToken cancellationToken)
    {
        input.Normalize();
        AccountService.Validate(input);
        await using var transaction = await repository.TransactionAsync(cancellationToken);
        var facility = await OwnedFacilities(actor).SingleOrDefaultAsync(item => item.FacilityId == id, cancellationToken);
        if (facility is null)
        {
            return false;
        }

        var oldValues = ProfileSnapshot(facility);
        facility.FacilityName = input.FacilityName;
        facility.Description = input.Description;
        facility.Address = input.Address;
        facility.Province = input.Province;
        facility.Ward = input.Ward;
        facility.PhoneNumber = input.PhoneNumber;
        facility.Email = input.Email;
        facility.OpeningTime = input.OpeningTime ?? throw new BusinessException("Thiếu giờ mở cửa.");
        facility.ClosingTime = input.ClosingTime ?? throw new BusinessException("Thiếu giờ đóng cửa.");
        facility.CoverImageUrl = input.CoverImageUrl;
        facility.BankName = input.BankName;
        facility.BankAccountNumber = input.BankAccountNumber;
        facility.BankAccountName = input.BankAccountName;
        if (repository.HasChanges())
        {
            facility.UpdatedAt = DateTime.UtcNow;
            access.Audit(actor, "UpdateProfile", nameof(Facility), id, id,
                oldValues: oldValues, newValues: ProfileSnapshot(facility));
            await repository.SaveAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<(bool Found, bool Changed)> SalesAsync(int actor, int id, bool open, CancellationToken cancellationToken)
    {
        await using var transaction = await repository.TransactionAsync(cancellationToken);
        var facility = await OwnedFacilities(actor).SingleOrDefaultAsync(item => item.FacilityId == id, cancellationToken);
        if (facility is null)
        {
            return (false, false);
        }

        var target = open ? FacilityStatus.Active : FacilityStatus.Inactive;
        if (facility.Status == target)
        {
            return (true, false);
        }

        if (facility.Status == FacilityStatus.Suspended)
        {
            throw new BusinessException("Cơ sở đang bị đình chỉ. Chỉ quản trị viên có quyền khôi phục.");
        }

        var allowed = open
            ? facility.Status is FacilityStatus.Approved or FacilityStatus.Inactive
            : facility.Status == FacilityStatus.Active;
        if (!allowed)
        {
            throw new BusinessException("Trạng thái hiện tại của cơ sở không cho phép thao tác này.");
        }

        if (open && !await HasSellableCourtAsync(id, cancellationToken))
        {
            throw new BusinessException("Cơ sở cần có ít nhất một sân đang hoạt động với giá cơ bản lớn hơn 0.");
        }

        var oldStatus = facility.Status;
        facility.Status = target;
        facility.UpdatedAt = DateTime.UtcNow;
        access.Audit(actor, open ? "OpenSales" : "CloseSales", nameof(Facility), id, id,
            oldValues: JsonSerializer.Serialize(new { Status = oldStatus }),
            newValues: JsonSerializer.Serialize(new { Status = target }));
        await repository.SaveAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (true, true);
    }

    private IQueryable<Facility> OwnedFacilities(int actor) =>
        repository.Query<Facility>().Where(facility => facility.OwnerId == actor);

    private Task<bool> HasSellableCourtAsync(int id, CancellationToken cancellationToken) => repository.Query<Court>()
        .AnyAsync(court => court.FacilityId == id && court.Status == CourtStatus.Active && court.BasePrice > 0, cancellationToken);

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
}
