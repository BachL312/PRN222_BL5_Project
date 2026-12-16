using Microsoft.EntityFrameworkCore;
using SportBooking.DAL;
using SportBooking.Models;

namespace SportBooking.BLL;

public sealed class AccessService(Repository repository)
{
    public Task<bool> IsAdminAsync(int userId) => repository.Query<UserRole>()
        .AnyAsync(x => x.UserId == userId && x.User.Status == "Active" && x.Role.RoleName == "Admin");

    public async Task RequireAdminAsync(int userId)
    {
        if (!await IsAdminAsync(userId))
        {
            throw new BusinessException("Bạn không có quyền quản trị.");
        }
    }

    public IQueryable<Facility> Facilities(int userId) => repository.Query<Facility>().Where(x =>
        x.OwnerId == userId && x.Owner.Status == "Active" && x.Owner.UserRoleUsers.Any(r => r.Role.RoleName == "Owner") ||
        x.FacilityStaffs.Any(s => s.UserId == userId && s.Status == "Active" && s.User.Status == "Active" && s.User.UserRoleUsers.Any(r => r.Role.RoleName == "Staff")));

    public Task<bool> CanOperateAsync(int userId, int facilityId) => Facilities(userId).AnyAsync(x => x.FacilityId == facilityId);

    public async Task RequireOperatorAsync(int userId, int facilityId)
    {
        if (!await CanOperateAsync(userId, facilityId))
        {
            throw new BusinessException("Bạn không được phân công tại cơ sở này.");
        }
    }

    public void Audit(int userId, string action, string entity, object id, int? facilityId = null,
        string? values = null, string? oldValues = null, string? newValues = null) => repository.Add(new AuditLog
    {
        UserId = userId,
        Action = action,
        EntityName = entity,
        EntityId = id.ToString(),
        FacilityId = facilityId,
        OldValues = oldValues,
        NewValues = newValues ?? (values == null ? null : System.Text.Json.JsonSerializer.Serialize(new { Detail = values })),
        CreatedAt = DateTime.UtcNow
    });
}
