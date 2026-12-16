using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SportBooking.DAL;
using SportBooking.Models;

namespace SportBooking.BLL;

public sealed class AccountService(Repository repository, IPasswordHasher<User> hasher)
{
    public async Task<AccountInfo?> FindAsync(int id) => await repository.Query<User>().AsNoTracking()
        .Where(x => x.UserId == id && x.Status == "Active")
        .Select(x => new AccountInfo(x.UserId, x.FullName, x.Email, x.PhoneNumber,
            x.UserRoleUsers.Select(r => r.Role.RoleName).ToList())).SingleOrDefaultAsync();

    public async Task<AccountInfo> LoginAsync(string email, string password)
    {
        var user = await repository.Query<User>().SingleOrDefaultAsync(x => x.Email == email.Trim() && x.Status == "Active");
        if (user is null || hasher.VerifyHashedPassword(user, user.PasswordHash, password) == PasswordVerificationResult.Failed)
        {
            throw new BusinessException("Email hoặc mật khẩu không hợp lệ.");
        }

        user.LastLoginAt = DateTime.UtcNow;
        await repository.SaveAsync();
        return await FindAsync(user.UserId)
            ?? throw new BusinessException("Email hoặc mật khẩu không hợp lệ.");
    }

    public async Task RegisterAsync(RegisterInput input)
    {
        Validate(input);
        var email = input.Email.Trim();
        if (await repository.Query<User>().AnyAsync(x => x.Email == email))
        {
            throw new BusinessException("Email đã được sử dụng.");
        }

        var role = await repository.Query<Role>().SingleAsync(x => x.RoleName == "Customer");
        var user = new User { FullName = input.FullName.Trim(), Email = email, PhoneNumber = input.PhoneNumber.Trim(), Status = "Active", CreatedAt = DateTime.UtcNow };
        user.PasswordHash = hasher.HashPassword(user, input.Password);
        user.UserRoleUsers.Add(new UserRole { RoleId = role.RoleId, AssignedAt = DateTime.UtcNow });
        repository.Add(user);
        try
        {
            await repository.SaveAsync();
        }
        catch (DbUpdateException)
        {
            throw new BusinessException("Không thể đăng ký. Email có thể vừa được sử dụng.");
        }
    }

    public async Task UpdateProfileAsync(int id, ProfileInput input)
    {
        Validate(input);
        var user = await repository.Query<User>().SingleAsync(x => x.UserId == id && x.Status == "Active");
        user.FullName = input.FullName.Trim();
        user.PhoneNumber = input.PhoneNumber.Trim();
        user.UpdatedAt = DateTime.UtcNow;
        await repository.SaveAsync();
    }

    public async Task ChangePasswordAsync(int id, PasswordInput input)
    {
        Validate(input);
        var user = await repository.Query<User>().SingleAsync(x => x.UserId == id && x.Status == "Active");
        if (hasher.VerifyHashedPassword(user, user.PasswordHash, input.CurrentPassword) == PasswordVerificationResult.Failed)
        {
            throw new BusinessException("Mật khẩu hiện tại không đúng.");
        }

        user.PasswordHash = hasher.HashPassword(user, input.NewPassword);
        user.UpdatedAt = DateTime.UtcNow;
        await repository.SaveAsync();
    }

    public static void Validate(object input)
    {
        var results = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
        if (!System.ComponentModel.DataAnnotations.Validator.TryValidateObject(input, new(input), results, true))
        {
            throw new BusinessException(string.Join(" ", results.Select(x => x.ErrorMessage)));
        }
    }
}
