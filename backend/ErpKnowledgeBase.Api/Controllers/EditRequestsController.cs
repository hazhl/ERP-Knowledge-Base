
using ErpKnowledgeBase.Api.Data;
using ErpKnowledgeBase.Api.DTOs.EditRequests;
using ErpKnowledgeBase.Api.Entities;
using ErpKnowledgeBase.Api.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ErpKnowledgeBase.Api.DTOs.Cases;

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


    // =====================================================
    // GET /api/edit-requests/{id}
    // =====================================================

    /// <summary>
    /// Returns a specific edit request and its complete
    /// documentation to the employee who submitted it.
    /// </summary>
    [HttpGet("{id:int}")]
    [Authorize(Roles = "Employee")]
    public async Task<IActionResult> GetMyEditRequestDetails(
        int id)
    {
        // 1. Validate the edit request ID.

        if (id <= 0)
        {
            return BadRequest(new
            {
                Message = "Invalid edit request ID."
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


        // 3. Retrieve the request only if it belongs
        // to the authenticated employee.

        var result = await _dbContext.CaseEditRequests
            .AsNoTracking()

            .Where(e =>
                e.EditRequestId == id &&
                e.RequestedByUserId == userId)

            .Select(e => new EditRequestDetailsDto
            {
                // Request summary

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

                IsOutdated =
                    e.Status == CaseEditRequestStatus.Pending &&
                    e.BaseRevisionId !=
                        e.Case.CurrentPublishedRevisionId,

                SubmittedAtUtc = e.SubmittedAtUtc,

                ReviewedAtUtc = e.ReviewedAtUtc,

                DecisionNote = e.DecisionNote,


                // Original published snapshot

                BaseRevision = new RevisionSnapshotDto
                {
                    RevisionId =
                        e.BaseRevision.RevisionId,

                    PublishedVersionNumber =
                        e.BaseRevision.PublishedVersionNumber,

                    PublishedAtUtc =
                        e.BaseRevision.PublishedAtUtc,

                    SubmittedAtUtc =
                        e.BaseRevision.SubmittedAtUtc,

                    ModuleId =
                        e.BaseRevision.ModuleId,

                    ModuleName =
                        e.BaseRevision.Module.Name,

                    ModuleArabicName =
                        e.BaseRevision.Module.ArabicName,

                    Title =
                        e.BaseRevision.Title,

                    ProblemDescription =
                        e.BaseRevision.ProblemDescription,

                    ErrorMessage =
                        e.BaseRevision.ErrorMessage,

                    RootCause =
                        e.BaseRevision.RootCause,

                    TroubleshootingSteps =
                        e.BaseRevision.TroubleshootingSteps,

                    Solution =
                        e.BaseRevision.Solution,

                    VerificationSteps =
                        e.BaseRevision.VerificationSteps,

                    SqlScript =
                        e.BaseRevision.SqlScript,

                    CodeExplanation =
                        e.BaseRevision.CodeExplanation,

                    ErpVersion =
                        e.BaseRevision.ErpVersion,

                    WarningsAndRisks =
                        e.BaseRevision.WarningsAndRisks,

                    Keywords =
                        e.BaseRevision.Keywords
                            .OrderBy(k => k.NormalizedKeyword)
                            .Select(k =>
                                k.DisplayKeyword ??
                                k.NormalizedKeyword)
                            .ToList(),

                    RelatedCases =
                        e.BaseRevision.RelatedCases
                            .Where(rc =>
                                rc.RelatedCase
                                    .CurrentPublishedRevisionId != null &&
                                rc.RelatedCase
                                    .CurrentPublishedRevision!
                                    .PublishedVersionNumber != null &&
                                rc.RelatedCase
                                    .CurrentPublishedRevision!
                                    .PublishedAtUtc != null)

                            .OrderBy(rc => rc.RelatedCaseId)

                            .Select(rc => new RelatedCaseDto
                            {
                                CaseId = rc.RelatedCaseId,

                                Title =
                                    rc.RelatedCase
                                        .CurrentPublishedRevision!.Title,

                                ModuleName =
                                    rc.RelatedCase
                                        .CurrentPublishedRevision!
                                        .Module.Name
                            })
                            .ToList(),

                    Attachments =
                        e.BaseRevision.Attachments
                            .OrderBy(a => a.AttachmentId)

                            .Select(a => new AttachmentMetadataDto
                            {
                                AttachmentId = a.AttachmentId,

                                DisplayFileName = a.DisplayFileName,

                                ContentType = a.ContentType,

                                SizeBytes = a.SizeBytes,

                                UploadedAtUtc = a.UploadedAtUtc
                            })
                            .ToList()
                },


                // Employee's proposed snapshot

                ProposedRevision = new RevisionSnapshotDto
                {
                    RevisionId =
                        e.ProposedRevision.RevisionId,

                    PublishedVersionNumber =
                        e.ProposedRevision.PublishedVersionNumber,

                    PublishedAtUtc =
                        e.ProposedRevision.PublishedAtUtc,

                    SubmittedAtUtc =
                        e.ProposedRevision.SubmittedAtUtc,

                    ModuleId =
                        e.ProposedRevision.ModuleId,

                    ModuleName =
                        e.ProposedRevision.Module.Name,

                    ModuleArabicName =
                        e.ProposedRevision.Module.ArabicName,

                    Title =
                        e.ProposedRevision.Title,

                    ProblemDescription =
                        e.ProposedRevision.ProblemDescription,

                    ErrorMessage =
                        e.ProposedRevision.ErrorMessage,

                    RootCause =
                        e.ProposedRevision.RootCause,

                    TroubleshootingSteps =
                        e.ProposedRevision.TroubleshootingSteps,

                    Solution =
                        e.ProposedRevision.Solution,

                    VerificationSteps =
                        e.ProposedRevision.VerificationSteps,

                    SqlScript =
                        e.ProposedRevision.SqlScript,

                    CodeExplanation =
                        e.ProposedRevision.CodeExplanation,

                    ErpVersion =
                        e.ProposedRevision.ErpVersion,

                    WarningsAndRisks =
                        e.ProposedRevision.WarningsAndRisks,

                    Keywords =
                        e.ProposedRevision.Keywords
                            .OrderBy(k => k.NormalizedKeyword)
                            .Select(k =>
                                k.DisplayKeyword ??
                                k.NormalizedKeyword)
                            .ToList(),

                    RelatedCases =
                        e.ProposedRevision.RelatedCases
                            .Where(rc =>
                                rc.RelatedCase
                                    .CurrentPublishedRevisionId != null &&
                                rc.RelatedCase
                                    .CurrentPublishedRevision!
                                    .PublishedVersionNumber != null &&
                                rc.RelatedCase
                                    .CurrentPublishedRevision!
                                    .PublishedAtUtc != null)

                            .OrderBy(rc => rc.RelatedCaseId)

                            .Select(rc => new RelatedCaseDto
                            {
                                CaseId = rc.RelatedCaseId,

                                Title =
                                    rc.RelatedCase
                                        .CurrentPublishedRevision!.Title,

                                ModuleName =
                                    rc.RelatedCase
                                        .CurrentPublishedRevision!
                                        .Module.Name
                            })
                            .ToList(),

                    Attachments =
                        e.ProposedRevision.Attachments
                            .OrderBy(a => a.AttachmentId)

                            .Select(a => new AttachmentMetadataDto
                            {
                                AttachmentId = a.AttachmentId,

                                DisplayFileName = a.DisplayFileName,

                                ContentType = a.ContentType,

                                SizeBytes = a.SizeBytes,

                                UploadedAtUtc = a.UploadedAtUtc
                            })
                            .ToList()
                }
            })

            .AsSplitQuery()
            .FirstOrDefaultAsync();


        // 4. Handle missing or unauthorized requests.

        if (result == null)
        {
            return NotFound(new
            {
                Message = "Edit request not found."
            });
        }


        // 5. Return the complete request.

        return Ok(result);
    }


}
