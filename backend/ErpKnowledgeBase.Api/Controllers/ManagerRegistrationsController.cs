
using ErpKnowledgeBase.Api.Data;
using ErpKnowledgeBase.Api.DTOs.Manager;
using ErpKnowledgeBase.Api.Entities;
using ErpKnowledgeBase.Api.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ErpKnowledgeBase.Api.Controllers;

/// <summary>
/// Manages employee registration approvals and rejections.
/// Accessible only to authenticated, active managers.
/// </summary>
[ApiController]
[Route("api/manager/registrations")]
[Authorize(Policy = "ManagerOnly")]
public class ManagerRegistrationsController : ControllerBase
{
    private readonly ApplicationDbContext _dbContext;
    private readonly UserManager<User> _userManager;

    public ManagerRegistrationsController(
        ApplicationDbContext dbContext,
        UserManager<User> userManager)
    {
        _dbContext = dbContext;
        _userManager = userManager;
    }

    // =====================================================
    // GET /api/manager/registrations/pending
    // =====================================================

    /// <summary>
    /// Returns all pending employee registration requests.
    /// </summary>
    [HttpGet("pending")]
    public async Task<IActionResult> GetPendingRegistrations()
    {
        var requests = await _dbContext.RegistrationRequests
            .AsNoTracking()
            .Where(r =>
                r.Status == RegistrationRequestStatus.Pending)
            .OrderBy(r => r.SubmittedAtUtc)
            .Select(r => new
            {
                r.RegistrationRequestId,
                r.RequesterUserId,
                r.Requester.FullName,
                r.Requester.Email,
                r.SubmittedAtUtc,
                Status = r.Status.ToString()
            })
            .ToListAsync();

        return Ok(requests);
    }

    // =====================================================
    // POST /api/manager/registrations/{id}/approve
    // =====================================================

    /// <summary>
    /// Approves a pending registration, activates the
    /// account, and assigns the Employee role.
    /// </summary>
    [HttpPost("{id:int}/approve")]
    public Task<IActionResult> ApproveRegistration(int id)
    {
        return ReviewRegistrationAsync(
            id,
            approve: true,
            decisionNote: null);
    }

    // =====================================================
    // POST /api/manager/registrations/{id}/reject
    // =====================================================

    /// <summary>
    /// Rejects a pending registration and stores feedback.
    /// </summary>
    [HttpPost("{id:int}/reject")]
    public Task<IActionResult> RejectRegistration(
        int id,
        [FromBody] RejectRegistrationDto request)
    {
        return ReviewRegistrationAsync(
            id,
            approve: false,
            decisionNote: request.DecisionNote);
    }

    // =====================================================
    // SHARED MANAGER REVIEW LOGIC
    // =====================================================

    /// <summary>
    /// Processes a manager's decision in one transaction.
    /// The request can transition from Pending only once.
    /// </summary>
    private async Task<IActionResult> ReviewRegistrationAsync(
        int requestId,
        bool approve,
        string? decisionNote)
    {
        // 1. Identify the authenticated manager.
        var managerId = _userManager.GetUserId(User);

        if (string.IsNullOrWhiteSpace(managerId))
        {
            return Unauthorized();
        }

        var now = DateTime.UtcNow;

        var newRequestStatus = approve
            ? RegistrationRequestStatus.Approved
            : RegistrationRequestStatus.Rejected;

        var newAccountStatus = approve
            ? AccountStatus.Active
            : AccountStatus.Rejected;

        var normalizedNote = string.IsNullOrWhiteSpace(decisionNote)
            ? null
            : decisionNote.Trim();

        // 2. Start one database transaction.
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync();

        // 3. Load the registration request.
        var registration = await _dbContext.RegistrationRequests
            .AsNoTracking()
            .FirstOrDefaultAsync(r =>
                r.RegistrationRequestId == requestId);

        if (registration == null)
        {
            return NotFound(new
            {
                Message = "Registration request not found."
            });
        }

        // 4. Only pending requests can be reviewed.
        if (registration.Status != RegistrationRequestStatus.Pending)
        {
            return Conflict(new
            {
                Message = "This registration has already been reviewed."
            });
        }

        var employee = await _userManager.FindByIdAsync(
            registration.RequesterUserId);

        if (employee == null ||
            employee.AccountStatus != AccountStatus.Pending)
        {
            return Conflict(new
            {
                Message = "The employee account is not pending."
            });
        }

        // 5. Conditionally update the registration request.
        // This prevents two managers from deciding it twice.
        var affectedRows = await _dbContext.RegistrationRequests
            .Where(r =>
                r.RegistrationRequestId == requestId &&
                r.Status == RegistrationRequestStatus.Pending)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(
                    r => r.Status,
                    newRequestStatus)
                .SetProperty(
                    r => r.ReviewedByUserId,
                    managerId)
                .SetProperty(
                    r => r.ReviewedAtUtc,
                    now)
                .SetProperty(
                    r => r.DecisionNote,
                    normalizedNote));

        if (affectedRows != 1)
        {
            return Conflict(new
            {
                Message = "Another manager already reviewed this request."
            });
        }

        // 6. Update the employee's account status.
        employee.AccountStatus = newAccountStatus;

        var updateResult = await _userManager.UpdateAsync(employee);

        if (!updateResult.Succeeded)
        {
            await transaction.RollbackAsync();

            return Conflict(new
            {
                Message = "Unable to update employee account."
            });
        }

        // 7. Assign Employee role only after approval.
        if (approve)
        {
            var roleResult = await _userManager.AddToRoleAsync(
                employee,
                "Employee");

            if (!roleResult.Succeeded)
            {
                await transaction.RollbackAsync();

                return Conflict(new
                {
                    Message = "Unable to assign Employee role."
                });
            }
        }

        // 8. Record the decision in the audit log.
        _dbContext.AuditLogs.Add(new AuditLog
        {
            ActorUserId = managerId,
            Action = approve
                ? "RegistrationApproved"
                : "RegistrationRejected",
            TargetType = "RegistrationRequest",
            TargetId = requestId.ToString(),
            Outcome = "Success",
            OccurredAtUtc = now,
            Metadata = approve
                ? "Employee account activated."
                : "Employee registration rejected."
        });

        // 9. Save and commit all changes together.
        await _dbContext.SaveChangesAsync();
        await transaction.CommitAsync();

        return Ok(new
        {
            RegistrationRequestId = requestId,
            Status = newRequestStatus.ToString(),
            AccountStatus = newAccountStatus.ToString(),
            Message = approve
                ? "Registration approved successfully."
                : "Registration rejected successfully."
        });
    }
}
