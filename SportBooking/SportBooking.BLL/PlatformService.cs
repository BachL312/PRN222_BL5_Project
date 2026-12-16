using Microsoft.EntityFrameworkCore;
using SportBooking.DAL;
using SportBooking.Models;

namespace SportBooking.BLL;

public sealed class PlatformService(Repository repository, AccessService access)
{
    public Task<List<OwnerApplication>> ApplicationsAsync(int actor) => repository.Query<OwnerApplication>().AsNoTracking()
        .Where(x => x.ApplicantId == actor).OrderByDescending(x => x.SubmittedAt).ToListAsync();

    public async Task<OwnerApplication> ApplicationAsync(int actor, int id, bool admin = false)
    {
        if (admin)
        {
            await access.RequireAdminAsync(actor);
        }

        return await repository.Query<OwnerApplication>().AsNoTracking().Include(a => a.Applicant)
                    .SingleOrDefaultAsync(a => a.ApplicationId == id && (admin || a.ApplicantId == actor))
                    ?? throw new BusinessException("Không tìm thấy hồ sơ.");
    }

    public async Task<int> SubmitApplicationAsync(int actor, ApplicationInput input, int? id)
    {
        AccountService.Validate(input);
        await using var tx = await repository.TransactionAsync();
        var application = id.HasValue ? await repository.Query<OwnerApplication>().SingleOrDefaultAsync(a => a.ApplicationId == id && a.ApplicantId == actor)
            ?? throw new BusinessException("Không tìm thấy hồ sơ.") : new OwnerApplication { ApplicantId = actor };
        if (id.HasValue && application.Status != "Rejected")
        {
            throw new BusinessException("Chỉ bổ sung hồ sơ đã bị từ chối.");
        }

        if (await repository.Query<OwnerApplication>().AnyAsync(a => a.ApplicantId == actor && a.Status == "Pending" && a.ApplicationId != id))
        {
            throw new BusinessException("Bạn đang có hồ sơ chờ duyệt.");
        }

        application.FacilityName = input.FacilityName.Trim();
        application.Address = input.Address.Trim();
        application.Province = input.Province.Trim();
        application.Ward = input.Ward.Trim();
        application.ContactPhone = input.ContactPhone.Trim();
        application.ContactEmail = input.ContactEmail.Trim();
        application.Description = input.Description;
        application.VerificationDocumentUrl = input.VerificationDocumentUrl;
        application.Status = "Pending";
        application.SubmittedAt = DateTime.UtcNow;
        application.ReviewedAt = null;
        application.ReviewedBy = null;
        application.RejectionReason = null;
        if (!id.HasValue)
        {
            repository.Add(application);
        }

        await repository.SaveAsync();
        access.Audit(actor, "Submit", "OwnerApplication", application.ApplicationId);
        await repository.SaveAsync();
        await tx.CommitAsync();
        return application.ApplicationId;
    }

    public async Task ReviewAsync(int actor, int id, bool approve, string? reason)
    {
        await access.RequireAdminAsync(actor);
        if (!approve && (string.IsNullOrWhiteSpace(reason) || reason.Length > 500))
        {
            throw new BusinessException("Nhập lý do từ chối tối đa 500 ký tự.");
        }

        await using var tx = await repository.TransactionAsync();
        var a = await repository.Query<OwnerApplication>().SingleOrDefaultAsync(x => x.ApplicationId == id && x.Status == "Pending")
            ?? throw new BusinessException("Hồ sơ không còn chờ duyệt.");
        a.Status = approve ? "Approved" : "Rejected";
        a.ReviewedAt = DateTime.UtcNow;
        a.ReviewedBy = actor;
        a.RejectionReason = approve ? null : reason;
        if (approve)
        {
            var role = await repository.Query<Role>().SingleAsync(r => r.RoleName == "Owner");
            if (!await repository.Query<UserRole>().AnyAsync(r => r.UserId == a.ApplicantId && r.RoleId == role.RoleId))
            {
                repository.Add(new UserRole { UserId = a.ApplicantId, RoleId = role.RoleId, AssignedBy = actor, AssignedAt = DateTime.UtcNow });
            }

            var facility = new Facility
            {
                OwnerId = a.ApplicantId,
                ApplicationId = a.ApplicationId,
                FacilityCode = "FC" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(),
                FacilityName = a.FacilityName,
                Address = a.Address,
                Province = a.Province,
                Ward = a.Ward,
                PhoneNumber = a.ContactPhone,
                Email = a.ContactEmail,
                Description = a.Description,
                OpeningTime = new(6, 0),
                ClosingTime = new(22, 0),
                Status = "Approved",
                CreatedAt = DateTime.UtcNow,
                FacilityPolicy = new FacilityPolicy
                {
                    DepositPercent = 30,
                    MinBookingMinutes = 60,
                    MaxBookingMinutes = 360,
                    SlotMinutes = 30,
                    MaxAdvanceDays = 30,
                    HoldMinutes = 30,
                    VerificationMinutes = 30,
                    FreeCancelHours = 24,
                    PartialCancelHours = 6,
                    PartialRefundPercent = 50,
                    NoShowMinutes = 30,
                    EarlyCheckInMinutes = 15,
                    UpdatedAt = DateTime.UtcNow
                }
            };
            repository.Add(facility);
        }
        access.Audit(actor, approve ? "Approve" : "Reject", "OwnerApplication", id, values: reason);
        await repository.SaveAsync();
        await tx.CommitAsync();
    }

    public Task<List<Complaint>> ComplaintsAsync(int actor) => repository.Query<Complaint>().AsNoTracking().Include(c => c.Facility)
        .Where(c => c.CustomerId == actor).OrderByDescending(c => c.CreatedAt).ToListAsync();

    public async Task CreateComplaintAsync(int actor, ComplaintInput input)
    {
        AccountService.Validate(input);
        if (!await repository.Query<Facility>().AnyAsync(f => f.FacilityId == input.FacilityId))
        {
            throw new BusinessException("Cơ sở không tồn tại.");
        }

        if (input.BookingId.HasValue && !await repository.Query<Booking>().AnyAsync(b => b.BookingId == input.BookingId && b.CustomerId == actor && b.FacilityId == input.FacilityId))
        {
            throw new BusinessException("Đơn khiếu nại phải thuộc tài khoản và cơ sở đã chọn.");
        }

        var c = new Complaint
        {
            CustomerId = actor,
            FacilityId = input.FacilityId,
            BookingId = input.BookingId,
            Title = input.Title.Trim(),
            Description = input.Description.Trim(),
            EvidenceUrl = input.EvidenceUrl,
            Status = "Pending",
            CreatedAt = DateTime.UtcNow
        };
        repository.Add(c);
        await repository.SaveAsync();
        access.Audit(actor, "Create", "Complaint", c.ComplaintId, c.FacilityId);
        await repository.SaveAsync();
    }

    public async Task<Dashboard> DashboardAsync(int actor)
    {
        await access.RequireAdminAsync(actor);
        return new(await repository.Query<User>().CountAsync(), await repository.Query<Facility>().CountAsync(), await repository.Query<Booking>().CountAsync(),
            await repository.Query<OwnerApplication>().CountAsync(a => a.Status == "Pending"), await repository.Query<Complaint>().CountAsync(c => c.Status == "Pending"),
            await repository.Query<Payment>().Where(p => p.Status == "Confirmed").SumAsync(p => (decimal?)(p.PaymentType == "Refund" ? -p.Amount : p.Amount)) ?? 0);
    }

    public async Task<List<User>> UsersAsync(int actor, string? query, string? status)
    {
        await access.RequireAdminAsync(actor);
        return await repository.Query<User>().AsNoTracking().Include(u => u.UserRoleUsers).ThenInclude(r => r.Role)
            .Where(u => (query == null || u.Email.Contains(query) || u.FullName.Contains(query)) && (status == null || u.Status == status))
            .OrderBy(u => u.UserId).Take(200).ToListAsync();
    }

    public async Task<User> UserAsync(int actor, int id)
    {
        await access.RequireAdminAsync(actor);
        return await repository.Query<User>().AsNoTracking().Include(u => u.UserRoleUsers).ThenInclude(r => r.Role).SingleOrDefaultAsync(u => u.UserId == id)
            ?? throw new BusinessException("Tài khoản không tồn tại.");
    }

    public async Task SetUserStatusAsync(int actor, int id, bool active)
    {
        await access.RequireAdminAsync(actor);
        if (actor == id)
        {
            throw new BusinessException("Không thể tự khóa tài khoản quản trị.");
        }

        var u = await repository.Query<User>().SingleOrDefaultAsync(u => u.UserId == id) ?? throw new BusinessException("Tài khoản không tồn tại.");
        u.Status = active ? "Active" : "Inactive";
        u.UpdatedAt = DateTime.UtcNow;
        access.Audit(actor, active ? "Unlock" : "Lock", "User", id);
        await repository.SaveAsync();
    }

    public async Task<List<OwnerApplication>> ReviewQueueAsync(int actor, string? status)
    {
        await access.RequireAdminAsync(actor);
        return await repository.Query<OwnerApplication>().AsNoTracking().Include(a => a.Applicant)
            .Where(a => status == null || a.Status == status).OrderByDescending(a => a.SubmittedAt).Take(200).ToListAsync();
    }

    public async Task<List<Facility>> FacilitiesAsync(int actor, string? query)
    {
        await access.RequireAdminAsync(actor);
        return await repository.Query<Facility>().AsNoTracking().Include(f => f.Owner)
            .Where(f => query == null || f.FacilityName.Contains(query) || f.Owner.FullName.Contains(query)).OrderBy(f => f.FacilityName).Take(200).ToListAsync();
    }

    public async Task<Facility> FacilityAsync(int actor, int id)
    {
        await access.RequireAdminAsync(actor);
        return await repository.Query<Facility>().AsNoTracking().Include(f => f.Owner).SingleOrDefaultAsync(f => f.FacilityId == id)
            ?? throw new BusinessException("Không tìm thấy cơ sở.");
    }

    public async Task SuspendAsync(int actor, int id, bool suspend, string? reason)
    {
        await access.RequireAdminAsync(actor);
        if (suspend && (string.IsNullOrWhiteSpace(reason) || reason.Length > 500))
        {
            throw new BusinessException("Nhập lý do đình chỉ tối đa 500 ký tự.");
        }

        var f = await repository.Query<Facility>().SingleOrDefaultAsync(f => f.FacilityId == id) ?? throw new BusinessException("Không tìm thấy cơ sở.");
        if (!suspend && f.Status != "Suspended")
        {
            throw new BusinessException("Cơ sở không bị đình chỉ.");
        }

        f.Status = suspend ? "Suspended" : "Inactive";
        f.SuspensionReason = suspend ? reason : null;
        f.UpdatedAt = DateTime.UtcNow;
        access.Audit(actor, suspend ? "Suspend" : "Restore", "Facility", id, id, reason);
        await repository.SaveAsync();
    }

    public async Task<List<SportCategory>> CategoriesAsync(int actor)
    {
        await access.RequireAdminAsync(actor);
        return await repository.Query<SportCategory>().AsNoTracking().OrderBy(c => c.CategoryName).ToListAsync();
    }

    public async Task SaveCategoryAsync(int actor, CategoryInput input)
    {
        await access.RequireAdminAsync(actor);
        AccountService.Validate(input);
        if (await repository.Query<SportCategory>().AnyAsync(c => c.CategoryName == input.CategoryName.Trim() && c.CategoryId != input.CategoryId))
        {
            throw new BusinessException("Tên môn đã tồn tại.");
        }

        var c = input.CategoryId == 0 ? new SportCategory { CreatedAt = DateTime.UtcNow } :
                    await repository.Query<SportCategory>().SingleOrDefaultAsync(c => c.CategoryId == input.CategoryId) ?? throw new BusinessException("Không tìm thấy môn.");
        c.CategoryName = input.CategoryName.Trim();
        c.Description = input.Description;
        c.IsActive = input.IsActive;
        if (input.CategoryId == 0)
        {
            repository.Add(c);
        }

        access.Audit(actor, "Save", "SportCategory", input.CategoryId);
        await repository.SaveAsync();
    }

    public async Task<List<Complaint>> ComplaintQueueAsync(int actor, string? status)
    {
        await access.RequireAdminAsync(actor);
        return await repository.Query<Complaint>().AsNoTracking().Include(c => c.Customer).Include(c => c.Facility)
            .Where(c => status == null || c.Status == status).OrderByDescending(c => c.CreatedAt).Take(200).ToListAsync();
    }

    public async Task<Complaint> ComplaintAsync(int actor, long id)
    {
        await access.RequireAdminAsync(actor);
        return await repository.Query<Complaint>().AsNoTracking().Include(c => c.Customer).Include(c => c.Facility)
            .SingleOrDefaultAsync(c => c.ComplaintId == id) ?? throw new BusinessException("Không tìm thấy khiếu nại.");
    }

    public async Task ResolveAsync(int actor, long id, string response)
    {
        await access.RequireAdminAsync(actor);
        if (string.IsNullOrWhiteSpace(response) || response.Length > 4000)
        {
            throw new BusinessException("Nhập nội dung xử lý tối đa 4.000 ký tự.");
        }

        var c = await repository.Query<Complaint>().SingleOrDefaultAsync(c => c.ComplaintId == id && c.Status == "Pending") ?? throw new BusinessException("Khiếu nại đã xử lý.");
        c.Status = "Resolved";
        c.AdminResponse = response;
        c.ResolvedAt = DateTime.UtcNow;
        c.ResolvedBy = actor;
        access.Audit(actor, "Resolve", "Complaint", id, c.FacilityId, response);
        await repository.SaveAsync();
    }

    public async Task<List<AuditLog>> AuditAsync(int actor, string? action, int? facilityId)
    {
        await access.RequireAdminAsync(actor);
        return await repository.Query<AuditLog>().AsNoTracking().Where(a => (action == null || a.Action.Contains(action)) && (facilityId == null || a.FacilityId == facilityId))
            .OrderByDescending(a => a.CreatedAt).Take(300).ToListAsync();
    }
}
