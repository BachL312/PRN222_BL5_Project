using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SportBooking.DAL;
using SportBooking.Models;

namespace SportBooking.BLL;

public sealed class BootstrapService(Repository repository, DatabaseSetup database, IPasswordHasher<User> hasher)
{
    public static string ExportSchema() => DatabaseSetup.Script();

    public async Task InitializeAsync(string? adminEmail, string? adminPassword, bool demo)
    {
        await database.InitializeAsync();
        foreach (var name in new[] { "Customer", "Owner", "Staff", "Admin" })
        {
            if (!await repository.Query<Role>().AnyAsync(r => r.RoleName == name))
            {
                repository.Add(new Role { RoleName = name });
            }
        }

        foreach (var name in new[] { "Cầu lông", "Bóng đá", "Pickleball", "Tennis", "Bóng rổ", "Bóng chuyền" })
        {
            if (!await repository.Query<SportCategory>().AnyAsync(c => c.CategoryName == name))
            {
                repository.Add(new SportCategory { CategoryName = name, IsActive = true, CreatedAt = DateTime.UtcNow });
            }
        }

        await repository.SaveAsync();
        if (!string.IsNullOrWhiteSpace(adminEmail) && !string.IsNullOrWhiteSpace(adminPassword))
        {
            if (adminPassword.Length < 12)
            {
                throw new BusinessException("Mật khẩu khởi tạo Admin phải có ít nhất 12 ký tự.");
            }

            await CreateAccount(adminEmail, adminPassword, "Quản trị viên", ["Admin", "Customer"]);
        }

        if (demo)
        {
            await DemoAsync();
        }
    }

    private async Task<User> CreateAccount(string email, string password, string name, string[] roles)
    {
        var existing = await repository.Query<User>().SingleOrDefaultAsync(u => u.Email == email);
        if (existing != null)
        {
            return existing;
        }

        var user = new User { Email = email, FullName = name, PhoneNumber = "0900000000", Status = "Active", CreatedAt = DateTime.UtcNow };
        user.PasswordHash = hasher.HashPassword(user, password);
        foreach (var role in await repository.Query<Role>().Where(r => roles.Contains(r.RoleName)).ToListAsync())
        {
            user.UserRoleUsers.Add(new UserRole { RoleId = role.RoleId, AssignedAt = DateTime.UtcNow });
        }

        repository.Add(user);
        await repository.SaveAsync();
        return user;
    }

    private async Task DemoAsync()
    {
        var reviewer = await repository.Query<UserRole>().Where(r => r.Role.RoleName == "Admin").Select(r => (int?)r.UserId).FirstOrDefaultAsync()
            ?? throw new BusinessException("Cần cấu hình tài khoản Admin trước khi seed dữ liệu demo.");
        var owner = await CreateAccount("owner@demo.local", "DemoOwner!2026", "Chủ sân mẫu", ["Owner", "Customer"]);
        var staff = await CreateAccount("staff@demo.local", "DemoStaff!2026", "Nhân viên mẫu", ["Staff"]);
        await CreateAccount("customer@demo.local", "DemoCustomer!2026", "Khách hàng mẫu", ["Customer"]);
        if (await repository.Query<Facility>().AnyAsync(f => f.FacilityCode == "DEMO01"))
        {
            return;
        }

        var a = new OwnerApplication
        {
            ApplicantId = owner.UserId,
            FacilityName = "SportBooking Arena",
            Address = "12 Đường Thể Thao",
            Province = "TP. Hồ Chí Minh",
            Ward = "Thủ Đức",
            ContactPhone = owner.PhoneNumber,
            ContactEmail = owner.Email,
            Status = "Approved",
            SubmittedAt = DateTime.UtcNow,
            ReviewedAt = DateTime.UtcNow
        };
        a.ReviewedBy = reviewer;
        repository.Add(a);
        await repository.SaveAsync();
        var category = await repository.Query<SportCategory>().FirstAsync(c => c.CategoryName == "Cầu lông");
        var f = new Facility
        {
            OwnerId = owner.UserId,
            ApplicationId = a.ApplicationId,
            FacilityCode = "DEMO01",
            FacilityName = a.FacilityName,
            Address = a.Address,
            Province = a.Province,
            Ward = a.Ward,
            PhoneNumber = a.ContactPhone,
            Email = a.ContactEmail,
            OpeningTime = new(6, 0),
            ClosingTime = new(22, 0),
            Status = "Active",
            CreatedAt = DateTime.UtcNow,
            Description = "Cơ sở minh họa cho các luồng đặt sân và vận hành.",
            BankName = "Ngân hàng mẫu",
            BankAccountNumber = "0000000000",
            BankAccountName = "TAI KHOAN MINH HOA",
            FacilityPolicy = new()
            {
                DepositPercent = 30,
                SlotMinutes = 30,
                MinBookingMinutes = 60,
                MaxBookingMinutes = 360,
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
        f.Courts.Add(new Court { CategoryId = category.CategoryId, CourtCode = "CL01", CourtName = "Sân cầu lông 01", BasePrice = 100000, IsIndoor = true, Status = "Active", CreatedAt = DateTime.UtcNow });
        f.Services.Add(new Service { ServiceCode = "WATER", ServiceName = "Nước suối", ServiceType = "Sale", Unit = "chai", UnitPrice = 10000, IsActive = true, CreatedAt = DateTime.UtcNow });
        f.FacilityStaffs.Add(new FacilityStaff { UserId = staff.UserId, EmployeeCode = "NV01", Position = "Lễ tân", Status = "Active", CreatedBy = owner.UserId, JoinedAt = DateTime.UtcNow });
        repository.Add(f);
        await repository.SaveAsync();
    }
}
