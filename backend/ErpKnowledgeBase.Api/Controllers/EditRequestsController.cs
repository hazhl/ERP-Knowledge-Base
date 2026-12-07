
using ErpKnowledgeBase.Api.Data;
using ErpKnowledgeBase.Api.DTOs.EditRequests;
using ErpKnowledgeBase.Api.Entities;
using ErpKnowledgeBase.Api.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ErpKnowledgeBase.Api.Controllers;

[ApiController]
[Route("api/edit-requests")]
[Authorize(Policy = "ActiveStaffRole")]
public class EditRequestsController : ControllerBase
{
    private readonly ApplicationDbContext _dbContext;

    private readonly UserManager<User> _userManager;

    public EditRequestsController(
        ApplicationDbContext dbContext,
        UserManager<User> userManager)
    {
        _dbContext = dbContext;
        _userManager = userManager;
    }


    // =====================================================
    // GET /api/edit-requests/my
    // =====================================================

    /// <summary>
    /// Returns the authenticated employee's
    /// own submitted edit requests.
    /// </summary>
    [HttpGet("my")]
    [Authorize(Roles = "Employee")]
    public async Task<IActionResult> GetMyEditRequests(
        [FromQuery] string? status = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        // 1. Validate pagination.

        if (page < 1)
        {
            return BadRequest(new
            {
                Message =
                    "Page must be greater than or equal to 1."
            });
        }

        if (pageSize < 1 || pageSize > 100)
        {
            return BadRequest(new
            {
                Message =
                    "Page size must be between 1 and 100."
            });
        }

        var offset = ((long)page - 1) * pageSize;

        if (offset > int.MaxValue)
        {
            return BadRequest(new
            {
                Message = "The requested page is too large."
            });
        }


        // 2. Identify the authenticated employee.

        var userId = _userManager.GetUserId(User);

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        if (User.IsInRole("Manager"))
        {
            return Forbid();
        }


        // 3. Select only the employee's own requests.

        var query = _dbContext.CaseEditRequests
            .AsNoTracking()
            .Where(e =>
                e.RequestedByUserId == userId);


        // 4. Apply optional status filtering.

        if (status != null)
        {
            var normalizedStatus =
                status.Trim().ToUpperInvariant();

            CaseEditRequestStatus? requestedStatus =
                normalizedStatus switch
                {
                    "PENDING" =>
                        CaseEditRequestStatus.Pending,

                    "APPROVED" =>
                        CaseEditRequestStatus.Approved,

                    "REJECTED" =>
                        CaseEditRequestStatus.Rejected,

                    _ => null
                };

            if (requestedStatus == null)
            {
                return BadRequest(new
                {
                    Message =
                        "Invalid status. Allowed values are Pending, Approved and Rejected."
                });
            }

            query = query.Where(e =>
                e.Status == requestedStatus.Value);
        }


        // 5. Count matching requests.

        var totalCount = await query.CountAsync();


        // 6. Retrieve the requested page.

        var requests = await query

            .OrderByDescending(e => e.SubmittedAtUtc)

            .ThenByDescending(e => e.EditRequestId)

            .Skip((int)offset)

            .Take(pageSize)

            .Select(e => new EditRequestListItemDto
            {
                EditRequestId = e.EditRequestId,

                CaseId = e.CaseId,

                CurrentCaseTitle =
                    e.Case.CurrentPublishedRevision != null
                        ? e.Case.CurrentPublishedRevision.Title
                        : e.BaseRevision.Title,

                ProposedTitle =
                    e.ProposedRevision.Title,

                BaseRevisionId =
                    e.BaseRevisionId,

                BaseVersionNumber =
                    e.BaseRevision.PublishedVersionNumber!.Value,

                ProposedRevisionId =
                    e.ProposedRevisionId,

                CurrentRevisionId =
                    e.Case.CurrentPublishedRevisionId,

                CurrentVersionNumber =
                    e.Case.CurrentPublishedRevision != null
                        ? e.Case.CurrentPublishedRevision
                            .PublishedVersionNumber
                        : null,

                Status = e.Status.ToString(),

                // Only unresolved requests can
                // currently be considered outdated.

                IsOutdated =
                    e.Status == CaseEditRequestStatus.Pending &&
                    e.BaseRevisionId !=
                        e.Case.CurrentPublishedRevisionId,

                SubmittedAtUtc =
                    e.SubmittedAtUtc,

                ReviewedAtUtc =
                    e.ReviewedAtUtc,

                DecisionNote =
                    e.DecisionNote
            })

            .ToListAsync();


        // 7. Calculate pagination information.

        var totalPages = (int)Math.Ceiling(
            totalCount / (double)pageSize);


        // 8. Return the response.

        return Ok(new PaginatedEditRequestsResponseDto
        {
            Items = requests,

            Page = page,

            PageSize = pageSize,

            TotalCount = totalCount,

            TotalPages = totalPages,

            HasPreviousPage =
                page > 1 && totalPages > 0,

            HasNextPage =
                page < totalPages
        });
    }
}
