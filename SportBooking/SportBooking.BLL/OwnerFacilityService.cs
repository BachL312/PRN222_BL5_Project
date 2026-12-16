using Microsoft.EntityFrameworkCore;
using SportBooking.DAL;
using SportBooking.Models;
using SportBooking.Areas.Owner.ViewModels;

namespace SportBooking.BLL;

// Existing S29/S30 functionality is retained; new Owner configuration is out of scope.
public sealed class OwnerFacilityService(Repository repository, AccessService access)
{
    public Task<List<FacilityListItemViewModel>> ListAsync(int actor) => repository.Query<Facility>().AsNoTracking()
        .Where(f => f.OwnerId == actor).OrderBy(f => f.FacilityName).Select(f => new FacilityListItemViewModel(f.FacilityId,
            f.FacilityCode, f.FacilityName, f.Address, f.Ward, f.Province, f.Status)).ToListAsync();

    private async Task<Facility> Find(int actor, int id) => await repository.Query<Facility>().SingleOrDefaultAsync(f => f.FacilityId == id && f.OwnerId == actor)
        ?? throw new BusinessException("Không tìm thấy cơ sở thuộc quyền sở hữu của bạn.");

    public async Task<FacilityDetailsViewModel> DetailsAsync(int actor, int id)
    {
        var f = await Find(actor, id);
        return new(f.FacilityId, f.FacilityCode, f.FacilityName, f.Status, f.SuspensionReason,
            FacilityProfileViewModel.IsWebUrl(f.CoverImageUrl) ? f.CoverImageUrl : null,
            await repository.Query<Court>().AnyAsync(c => c.FacilityId == id && c.Status == "Active" && c.BasePrice > 0),
            new()
            {
                FacilityName = f.FacilityName,
                Description = f.Description,
                Address = f.Address,
                Province = f.Province,
                Ward = f.Ward,
                PhoneNumber = f.PhoneNumber,
                Email = f.Email,
                OpeningTime = f.OpeningTime,
                ClosingTime = f.ClosingTime,
                CoverImageUrl = f.CoverImageUrl,
                BankName = f.BankName,
                BankAccountName = f.BankAccountName,
                BankAccountNumber = f.BankAccountNumber
            });
    }

    public async Task UpdateAsync(int actor, int id, FacilityProfileViewModel input)
    {
        input.Normalize();
        AccountService.Validate(input);
        await using var tx = await repository.TransactionAsync();
        var f = await Find(actor, id);
        f.FacilityName = input.FacilityName;
        f.Description = input.Description;
        f.Address = input.Address;
        f.Province = input.Province;
        f.Ward = input.Ward;
        f.PhoneNumber = input.PhoneNumber;
        f.Email = input.Email;
        f.OpeningTime = input.OpeningTime ?? throw new BusinessException("Thiếu giờ mở cửa.");
        f.ClosingTime = input.ClosingTime ?? throw new BusinessException("Thiếu giờ đóng cửa.");
        f.CoverImageUrl = input.CoverImageUrl;
        f.BankName = input.BankName;
        f.BankAccountNumber = input.BankAccountNumber;
        f.BankAccountName = input.BankAccountName;
        f.UpdatedAt = DateTime.UtcNow;
        access.Audit(actor, "UpdateProfile", "Facility", id, id);
        await repository.SaveAsync();
        await tx.CommitAsync();
    }

    public async Task SalesAsync(int actor, int id, bool open)
    {
        await using var tx = await repository.TransactionAsync();
        var f = await Find(actor, id);
        if (f.Status == "Suspended")
        {
            throw new BusinessException("Cơ sở đang bị đình chỉ. Chỉ quản trị viên có quyền khôi phục.");
        }

        if (open && f.Status is not ("Approved" or "Inactive" or "Active"))
        {
            throw new BusinessException("Trạng thái cơ sở không cho phép mở bán.");
        }

        if (open && !await repository.Query<Court>().AnyAsync(c => c.FacilityId == id && c.Status == "Active" && c.BasePrice > 0))
        {
            throw new BusinessException("Cơ sở cần có sân hoạt động với giá cơ bản lớn hơn 0.");
        }

        f.Status = open ? "Active" : "Inactive";
        f.UpdatedAt = DateTime.UtcNow;
        access.Audit(actor, open ? "OpenSales" : "CloseSales", "Facility", id, id);
        await repository.SaveAsync();
        await tx.CommitAsync();
    }
}
