using System.Data;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.EntityFrameworkCore;
using SportBooking.Constants;
using SportBooking.Models;
using SportBooking.ViewModels.Owner;

namespace SportBooking.Controllers.Owner;

public sealed class StaffController(AppDbContext db, IPasswordHasher<User> passwordHasher) : OwnerController(db)
{
    [HttpGet]
    public async Task<IActionResult> Index([FromRoute(Name = "id")] int facilityId, CancellationToken cancellationToken)
    {
        var facility = await FindOwnedFacilityAsync(facilityId, cancellationToken);
        if (facility is null)
        {
            return NotFound();
        }

        var assignments = await OwnedAssignments(facilityId).AsNoTracking()
            .OrderBy(assignment => assignment.User.FullName).ThenBy(assignment => assignment.FacilityStaffId)
            .Select(assignment => new StaffListItem(assignment.FacilityStaffId, assignment.User.FullName,
                assignment.User.Email, assignment.EmployeeCode, assignment.Position, assignment.Status))
            .ToListAsync(cancellationToken);
        return View(new StaffListViewModel(facilityId, facility.FacilityName, assignments));
    }

    [HttpGet]
    public async Task<IActionResult> Create(
        [FromRoute(Name = "id")] int facilityId, [FromQuery] bool createAccount, CancellationToken cancellationToken)
    {
        var facility = await FindOwnedFacilityAsync(facilityId, cancellationToken);
        return facility is null
            ? NotFound()
            : View(new StaffProvisionViewModel(facilityId, facility.FacilityName, new() { CreateAccount = createAccount }));
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromRoute(Name = "id")] int facilityId,
        [Bind(Prefix = nameof(StaffProvisionViewModel.Input)), ValidateNever] StaffProvisionInput input,
        CancellationToken cancellationToken)
    {
        input.Normalize();
        input.Email = input.Email?.Trim() ?? string.Empty;
        input.FullName = input.FullName?.Trim();
        input.PhoneNumber = input.PhoneNumber?.Trim();
        TryValidateModel(input, nameof(StaffProvisionViewModel.Input));

        try
        {
            await using var transaction = await Db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellationToken);
            var facility = await FindOwnedFacilityAsync(facilityId, cancellationToken);
            if (facility is null)
            {
                return NotFound();
            }
            if (!ModelState.IsValid)
            {
                return ProvisionView(facility, input);
            }

            var user = await Db.Users.SingleOrDefaultAsync(account => account.Email == input.Email, cancellationToken);
            if (user is not null)
            {
                var existingId = await OwnedAssignments(facilityId).Where(assignment => assignment.UserId == user.UserId)
                    .Select(assignment => (int?)assignment.FacilityStaffId).SingleOrDefaultAsync(cancellationToken);
                if (existingId is int assignmentId)
                {
                    return AlreadyAssigned(facilityId, assignmentId);
                }
                if (input.CreateAccount)
                {
                    ModelState.AddModelError("Input.Email", "Email đã có tài khoản. Chọn phân công tài khoản có sẵn.");
                }
            }
            else if (!input.CreateAccount)
            {
                ModelState.AddModelError("Input.Email", "Không tìm thấy tài khoản có email này.");
            }

            await ValidateCodeAsync(facilityId, null, input.EmployeeCode, cancellationToken);
            if (!ModelState.IsValid)
            {
                return ProvisionView(facility, input);
            }

            var staffRoleId = await Db.Roles.Where(role => role.RoleName == "Staff")
                .Select(role => (int?)role.RoleId).SingleOrDefaultAsync(cancellationToken);
            if (staffRoleId is null)
            {
                ModelState.AddModelError(string.Empty, "Hệ thống chưa có vai trò Nhân viên. Liên hệ quản trị viên.");
                return ProvisionView(facility, input);
            }

            if (user is null)
            {
                user = new User
                {
                    Email = input.Email,
                    FullName = input.FullName!,
                    PhoneNumber = input.PhoneNumber!,
                    Status = "Active"
                };
                user.PasswordHash = passwordHasher.HashPassword(user, input.Password!);
                Db.Users.Add(user);
            }

            var userId = user.UserId;
            if (userId == 0 || !await Db.UserRoles.AnyAsync(
                role => role.UserId == userId && role.RoleId == staffRoleId, cancellationToken))
            {
                Db.UserRoles.Add(new UserRole { User = user, RoleId = staffRoleId.Value, AssignedBy = OwnerId });
            }

            var assignment = new FacilityStaff
            {
                FacilityId = facilityId,
                User = user,
                EmployeeCode = input.EmployeeCode,
                Position = input.Position,
                Status = FacilityStaffStatus.Active,
                CreatedBy = OwnerId
            };
            Db.FacilityStaffs.Add(assignment);
            await Db.SaveChangesAsync(cancellationToken);
            RecordAudit(facilityId, input.CreateAccount ? "CreateStaffAccount" : "AssignStaff", nameof(FacilityStaff),
                assignment.FacilityStaffId, null, Snapshot(assignment));
            await Db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            TempData["Success"] = input.CreateAccount ? "Đã tạo tài khoản và phân công nhân viên." : "Đã phân công nhân viên.";
            return RedirectToAction(nameof(Edit), new { id = assignment.FacilityStaffId, facilityId });
        }
        catch (Exception exception) when (IsConcurrentWrite(exception) || GetSqlErrorNumber(exception) is 2601 or 2627)
        {
            Db.ChangeTracker.Clear();
            var facility = await FindOwnedFacilityAsync(facilityId, cancellationToken);
            if (facility is null)
            {
                return NotFound();
            }
            var existingId = await OwnedAssignments(facilityId).Where(assignment => assignment.User.Email == input.Email)
                .Select(assignment => (int?)assignment.FacilityStaffId).SingleOrDefaultAsync(cancellationToken);
            if (existingId is int assignmentId)
            {
                return AlreadyAssigned(facilityId, assignmentId);
            }
            ModelState.AddModelError(string.Empty, "Dữ liệu nhân viên vừa thay đổi. Kiểm tra email và mã nhân viên rồi thử lại.");
            return ProvisionView(facility, input);
        }
    }

    [HttpGet]
    public Task<IActionResult> Edit(
        [FromQuery] int facilityId, [FromRoute(Name = "id")] int assignmentId, CancellationToken cancellationToken) =>
        EditFormAsync(facilityId, assignmentId, null, cancellationToken);

    [HttpPost]
    public async Task<IActionResult> Edit(
        [FromQuery] int facilityId, [FromRoute(Name = "id")] int assignmentId,
        [Bind(Prefix = nameof(StaffEditViewModel.Input)), ValidateNever] StaffEditInput input,
        CancellationToken cancellationToken)
    {
        input.Normalize();
        TryValidateModel(input, nameof(StaffEditViewModel.Input));

        try
        {
            await using var transaction = await Db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellationToken);
            var assignment = await AssignmentDetails(facilityId)
                .SingleOrDefaultAsync(item => item.FacilityStaffId == assignmentId, cancellationToken);
            if (assignment is null)
            {
                return NotFound();
            }

            var before = Snapshot(assignment);
            if (input.Version != FormVersion(before))
            {
                ModelState.AddModelError(string.Empty, "Phân công đã thay đổi. Mở lại trang để xem dữ liệu mới.");
            }
            if (ModelState.IsValid)
            {
                await ValidateCodeAsync(facilityId, assignmentId, input.EmployeeCode, cancellationToken);
            }
            if (!ModelState.IsValid)
            {
                return View(ToEditView(assignment, input));
            }

            assignment.EmployeeCode = input.EmployeeCode;
            assignment.Position = input.Position;
            if (Db.ChangeTracker.HasChanges())
            {
                RecordAudit(facilityId, "UpdateStaffAssignment", nameof(FacilityStaff), assignmentId, before, Snapshot(assignment));
                await Db.SaveChangesAsync(cancellationToken);
            }
            await transaction.CommitAsync(cancellationToken);
            TempData["Success"] = "Đã lưu phân công.";
            return RedirectToAction(nameof(Edit), new { id = assignmentId, facilityId });
        }
        catch (Exception exception) when (IsConcurrentWrite(exception) || GetSqlErrorNumber(exception) is 2601 or 2627)
        {
            Db.ChangeTracker.Clear();
            ModelState.AddModelError(string.Empty, "Dữ liệu phân công vừa thay đổi. Kiểm tra mã nhân viên rồi thử lại.");
            return await EditFormAsync(facilityId, assignmentId, input, cancellationToken);
        }
    }

    [HttpPost]
    public async Task<IActionResult> SetStatus(
        [FromQuery] int facilityId, [FromRoute(Name = "id")] int assignmentId, [FromForm] string? status,
        [FromForm] string? version, CancellationToken cancellationToken)
    {
        try
        {
            await using var transaction = await Db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellationToken);
            var assignment = await OwnedAssignments(facilityId)
                .SingleOrDefaultAsync(item => item.FacilityStaffId == assignmentId, cancellationToken);
            if (assignment is null)
            {
                return NotFound();
            }
            if (status is not (FacilityStaffStatus.Active or FacilityStaffStatus.Suspended))
            {
                return AssignmentError(facilityId, assignmentId, "Trạng thái phân công không hợp lệ.");
            }
            if (assignment.Status is not (FacilityStaffStatus.Active or FacilityStaffStatus.Suspended))
            {
                return AssignmentError(facilityId, assignmentId, "Nhân viên đã nghỉ việc. Không thể đổi quyền từ phân công này.");
            }

            var before = Snapshot(assignment);
            if (version != FormVersion(before))
            {
                return AssignmentError(facilityId, assignmentId, "Phân công đã thay đổi. Kiểm tra lại quyền tại cơ sở.");
            }
            if (assignment.Status != status)
            {
                assignment.Status = status;
                RecordAudit(facilityId, status == FacilityStaffStatus.Active ? "ResumeStaffAssignment" : "SuspendStaffAssignment",
                    nameof(FacilityStaff), assignmentId, before, Snapshot(assignment));
                await Db.SaveChangesAsync(cancellationToken);
            }
            await transaction.CommitAsync(cancellationToken);
            TempData["Success"] = status == FacilityStaffStatus.Active
                ? "Đã mở quyền tại cơ sở." : "Đã khóa quyền tại cơ sở.";
            return RedirectToAction(nameof(Edit), new { id = assignmentId, facilityId });
        }
        catch (Exception exception) when (IsConcurrentWrite(exception))
        {
            return AssignmentError(facilityId, assignmentId, "Phân công vừa thay đổi. Kiểm tra lại quyền tại cơ sở.");
        }
    }

    private async Task<IActionResult> EditFormAsync(
        int facilityId, int assignmentId, StaffEditInput? input, CancellationToken cancellationToken)
    {
        var assignment = await AssignmentDetails(facilityId).AsNoTracking()
            .SingleOrDefaultAsync(item => item.FacilityStaffId == assignmentId, cancellationToken);
        return assignment is null ? NotFound() : View(nameof(Edit), ToEditView(assignment, input));
    }

    private async Task ValidateCodeAsync(
        int facilityId, int? assignmentId, string code, CancellationToken cancellationToken)
    {
        if (!code.All(char.IsAscii) && !await CanStoreCodeAsync(code, cancellationToken))
        {
            ModelState.AddModelError("Input.EmployeeCode", "Mã nhân viên chứa ký tự hoặc độ dài mà cơ sở dữ liệu không hỗ trợ.");
        }
        else if (await OwnedAssignments(facilityId).AnyAsync(
            item => item.FacilityStaffId != assignmentId && item.EmployeeCode == code, cancellationToken))
        {
            ModelState.AddModelError("Input.EmployeeCode", "Mã nhân viên đã được sử dụng trong cơ sở này.");
        }
    }

    private IQueryable<FacilityStaff> OwnedAssignments(int facilityId) =>
        OwnedFacilities.Where(facility => facility.FacilityId == facilityId).SelectMany(facility => facility.FacilityStaffs);

    private IQueryable<FacilityStaff> AssignmentDetails(int facilityId) =>
        OwnedAssignments(facilityId).Include(assignment => assignment.Facility).Include(assignment => assignment.User);

    private IActionResult ProvisionView(Facility facility, StaffProvisionInput input)
    {
        input.Password = null;
        ModelState.SetModelValue("Input.Password", null, null);
        return View(nameof(Create), new StaffProvisionViewModel(facility.FacilityId, facility.FacilityName, input));
    }

    private IActionResult AlreadyAssigned(int facilityId, int assignmentId)
    {
        TempData["Success"] = "Tài khoản đã được phân công tại cơ sở này. Bạn có thể chỉnh sửa phân công hiện có.";
        return RedirectToAction(nameof(Edit), new { id = assignmentId, facilityId });
    }

    private IActionResult AssignmentError(int facilityId, int assignmentId, string message)
    {
        TempData["StaffError"] = message;
        return RedirectToAction(nameof(Edit), new { id = assignmentId, facilityId });
    }

    private static StaffEditViewModel ToEditView(FacilityStaff assignment, StaffEditInput? input) =>
        new(assignment.FacilityId, assignment.Facility.FacilityName, assignment.FacilityStaffId,
            assignment.User.FullName, assignment.User.Email, assignment.Status, input ?? new()
            {
                EmployeeCode = assignment.EmployeeCode,
                Position = assignment.Position,
                Version = FormVersion(Snapshot(assignment))
            });

    private static string Snapshot(FacilityStaff assignment) => JsonSerializer.Serialize(new
    {
        assignment.UserId,
        assignment.EmployeeCode,
        assignment.Position,
        assignment.Status
    });
}
