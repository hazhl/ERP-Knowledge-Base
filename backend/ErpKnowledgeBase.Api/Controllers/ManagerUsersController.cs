
using ErpKnowledgeBase.Api.Data;
using ErpKnowledgeBase.Api.Entities;
using ErpKnowledgeBase.Api.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ErpKnowledgeBase.Api.Controllers;

/// <summary>
/// Handles employee account management.
/// Accessible only to authorized, active managers.
/// </summary>
[ApiController]
[Route("api/manager/users")]
[Authorize(Policy = "ManagerOnly")]
public class ManagerUsersController : ControllerBase
{
    private readonly ApplicationDbContext _dbContext;
    private readonly UserManager<User> _userManager;

    public ManagerUsersController(
        ApplicationDbContext dbContext,
        UserManager<User> userManager)
    {
        _dbContext = dbContext;
        _userManager = userManager;
    }

    // =====================================================
    // GET /api/manager/users
    // =====================================================

    /// <summary>
    /// Returns employee accounts, excluding managers.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetEmployees()
    {
        var employees = await GetEmployeeQuery()
            .AsNoTracking()
            .OrderBy(u => u.FullName)
            .Select(u => new
            {
                u.Id,
                u.FullName,
                u.Email,
                u.AccountStatus,
                u.CreatedAtUtc
            })
            .ToListAsync();

        return Ok(employees.Select(u => new
        {
            u.Id,
            u.FullName,
            u.Email,
            AccountStatus = u.AccountStatus.ToString(),
            u.CreatedAtUtc
        }));
    }

    // =====================================================
    // GET /api/manager/users/{id}
    // =====================================================

    /// <summary>
    /// Returns details of a specific employee account.
    /// </summary>
    [HttpGet("{id}")]
    public async Task<IActionResult> GetEmployee(string id)
    {
        var employee = await GetEmployeeQuery()
            .AsNoTracking()
            .Where(u => u.Id == id)
            .Select(u => new
            {
                u.Id,
                u.FullName,
                u.Email,
                u.AccountStatus,
                u.CreatedAtUtc
            })
            .FirstOrDefaultAsync();

        if (employee == null)
        {
            return NotFound(new
            {
                Message = "Employee account not found."
            });
        }

        return Ok(new
        {
            employee.Id,
            employee.FullName,
            employee.Email,
            AccountStatus = employee.AccountStatus.ToString(),
            employee.CreatedAtUtc
        });
    }

    // =====================================================
    // POST /api/manager/users/{id}/deactivate
    // =====================================================

    /// <summary>
    /// Deactivates an active employee without deleting data.
    /// </summary>
    [HttpPost("{id}/deactivate")]
    public Task<IActionResult> DeactivateEmployee(string id)
    {
        return ChangeAccountStatusAsync(
            id,
            AccountStatus.Deactivated);
    }

    // =====================================================
    // POST /api/manager/users/{id}/reactivate
    // =====================================================

    /// <summary>
    /// Reactivates a previously approved employee.
    /// </summary>
    [HttpPost("{id}/reactivate")]
    public Task<IActionResult> ReactivateEmployee(string id)
    {
        return ChangeAccountStatusAsync(
            id,
            AccountStatus.Active);
    }

    // =====================================================
    // SHARED ACCOUNT MANAGEMENT LOGIC
    // =====================================================

    private async Task<IActionResult> ChangeAccountStatusAsync(
        string employeeId,
        AccountStatus newStatus)
    {
        // 1. Identify the authenticated manager.
        var managerId = _userManager.GetUserId(User);

        if (string.IsNullOrWhiteSpace(managerId))
        {
            return Unauthorized();
        }

        // 2. Prevent managers from modifying themselves.
        if (employeeId == managerId)
        {
            return BadRequest(new
            {
                Message = "You cannot modify your own account."
            });
        }

        // 3. Start a transaction for the account change
        // and its corresponding audit event.
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync();

        var employee = await _userManager.FindByIdAsync(
            employeeId);

        if (employee == null)
        {
            return NotFound(new
            {
                Message = "Employee account not found."
            });
        }

        // 4. Protect manager accounts.
        if (await _userManager.IsInRoleAsync(
            employee, "Manager"))
        {
            return BadRequest(new
            {
                Message = "Manager accounts cannot be modified here."
            });
        }

        // 5. Ensure the target has the Employee role.
        if (!await _userManager.IsInRoleAsync(
            employee, "Employee"))
        {
            return BadRequest(new
            {
                Message = "The selected account is not an employee."
            });
        }

        // 6. Validate the requested status transition.
        var previousStatus = employee.AccountStatus;

        if (newStatus == AccountStatus.Deactivated &&
            previousStatus != AccountStatus.Active)
        {
            return Conflict(new
            {
                Message = "Only active employees can be deactivated."
            });
        }

        if (newStatus == AccountStatus.Active)
        {
            if (previousStatus != AccountStatus.Deactivated)
            {
                return Conflict(new
                {
                    Message = "Only deactivated employees can be reactivated."
                });
            }

            // Reactivation must not bypass registration approval.
            var wasApproved = await _dbContext.RegistrationRequests
                .AnyAsync(r =>
                    r.RequesterUserId == employeeId &&
                    r.Status == RegistrationRequestStatus.Approved);

            if (!wasApproved)
            {
                return Conflict(new
                {
                    Message = "The employee has no approved registration."
                });
            }
        }

        // 7. Update the account status and security stamp.
        employee.AccountStatus = newStatus;

        var result = await _userManager
            .UpdateSecurityStampAsync(employee);

        if (!result.Succeeded)
        {
            await transaction.RollbackAsync();

            return Conflict(new
            {
                Message = "Unable to update employee account."
            });
        }

        // 8. Record the account status change.
        _dbContext.AuditLogs.Add(new AuditLog
        {
            ActorUserId = managerId,

            Action = newStatus == AccountStatus.Deactivated
                ? "AccountDeactivated"
                : "AccountReactivated",

            TargetType = "User",
            TargetId = employee.Id,
            Outcome = "Success",
            OccurredAtUtc = DateTime.UtcNow,

            Metadata =
                $"Account status changed from " +
                $"{previousStatus} to {newStatus}."
        });

        // 9. Commit the account change and audit event.
        await _dbContext.SaveChangesAsync();
        await transaction.CommitAsync();

        return Ok(new
        {
            employee.Id,
            employee.FullName,
            PreviousStatus = previousStatus.ToString(),
            AccountStatus = newStatus.ToString(),

            Message = newStatus == AccountStatus.Deactivated
                ? "Employee deactivated successfully."
                : "Employee reactivated successfully."
        });
    }

    // =====================================================
    // EMPLOYEE QUERY
    // =====================================================

    /// <summary>
    /// Selects accounts assigned the Employee role,
    /// while excluding accounts assigned the Manager role.
    /// </summary>
    private IQueryable<User> GetEmployeeQuery()
    {
        return _dbContext.Users.Where(u =>
            _dbContext.UserRoles.Any(ur =>
                ur.UserId == u.Id &&
                _dbContext.Roles.Any(r =>
                    r.Id == ur.RoleId &&
                    r.NormalizedName == "EMPLOYEE"))
            &&
            !_dbContext.UserRoles.Any(ur =>
                ur.UserId == u.Id &&
                _dbContext.Roles.Any(r =>
                    r.Id == ur.RoleId &&
                    r.NormalizedName == "MANAGER")));
    }
}
