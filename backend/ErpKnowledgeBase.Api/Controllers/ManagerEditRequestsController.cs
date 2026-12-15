using System.Data;
using ErpKnowledgeBase.Api.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using ErpKnowledgeBase.Api.Data;
using ErpKnowledgeBase.Api.DTOs.Manager.EditRequests;
using ErpKnowledgeBase.Api.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ErpKnowledgeBase.Api.DTOs.EditRequests;
using ErpKnowledgeBase.Api.DTOs.Cases;

namespace ErpKnowledgeBase.Api.Controllers;

/// <summary>
/// Manages employee edit request reviews.
/// Accessible only to authenticated, active managers.
/// </summary>
[ApiController]
[Route("api/manager/edit-requests")]
[Authorize(Policy = "ManagerOnly")]
public class ManagerEditRequestsController : ControllerBase
{
    private readonly ApplicationDbContext _dbContext;

    private readonly UserManager<User> _userManager;

    public ManagerEditRequestsController(
        ApplicationDbContext dbContext,
        UserManager<User> userManager)
    {
        _dbContext = dbContext;
        _userManager = userManager;
    }


    // =====================================================
    // GET /api/manager/edit-requests/pending
    // =====================================================

    /// <summary>
    /// Returns a paginated queue of pending edit requests,
    /// including author and requester information.
    /// </summary>
    [HttpGet("pending")]
    public async Task<IActionResult> GetPendingEditRequests(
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
                Message =
                    "The requested page is too large."
            });
        }


        // 2. Select pending requests only.

        var query = _dbContext.CaseEditRequests
            .AsNoTracking()
            .Where(e =>
                e.Status == CaseEditRequestStatus.Pending);


        // 3. Count pending requests.

        var totalCount = await query.CountAsync();


        // 4. Retrieve the requested page.
        // Oldest requests appear first.

        var requests = await query

            .OrderBy(e => e.SubmittedAtUtc)

            .ThenBy(e => e.EditRequestId)

            .Skip((int)offset)

            .Take(pageSize)

            .Select(e => new ManagerEditRequestListItemDto
            {
                // Request information

                EditRequestId = e.EditRequestId,

                CaseId = e.CaseId,

                CurrentCaseTitle =
                    e.Case.CurrentPublishedRevision != null
                        ? e.Case.CurrentPublishedRevision.Title
                        : e.BaseRevision.Title,

                ProposedTitle =
                    e.ProposedRevision.Title,


                // Revision information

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


                // Request status

                Status = e.Status.ToString(),

                IsOutdated =
                    e.BaseRevisionId !=
                        e.Case.CurrentPublishedRevisionId,

                SubmittedAtUtc =
                    e.SubmittedAtUtc,

                ReviewedAtUtc =
                    e.ReviewedAtUtc,

                DecisionNote =
                    e.DecisionNote,


                // Original case author

                AuthorUserId =
                    e.Case.AuthorUserId,

                AuthorName =
                    e.Case.Author.FullName,

                AuthorEmail =
                    e.Case.Author.Email,


                // Employee who submitted the proposal

                RequestedByUserId =
                    e.RequestedByUserId,

                RequestedByName =
                    e.RequestedBy.FullName,

                RequestedByEmail =
                    e.RequestedBy.Email,


                // Proposed ERP module

                ModuleId =
                    e.ProposedRevision.ModuleId,

                ModuleName =
                    e.ProposedRevision.Module.Name,

                ModuleArabicName =
                    e.ProposedRevision.Module.ArabicName,


                // Pending requests have no reviewer yet.

                ReviewedByUserId = null,

                ReviewedByName = null,

                ReviewedByEmail = null,


                // Available review actions

                CanApprove =
                    e.Case.CurrentPublishedRevisionId != null &&
                    e.BaseRevisionId ==
                        e.Case.CurrentPublishedRevisionId,

                CanReject = true
            })

            .ToListAsync();


        // 5. Calculate pagination information.

        var totalPages = (int)Math.Ceiling(
            totalCount / (double)pageSize);


        // 6. Return the manager review queue.

        return Ok(
            new PaginatedManagerEditRequestsResponseDto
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
    // GET /api/manager/edit-requests/{id}
    // =====================================================

    /// <summary>
    /// Returns complete manager review details, including
    /// base, proposed and current published revisions.
    /// </summary>
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetEditRequestDetails(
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


        // 2. Retrieve request and manager-only information.

        var result = await _dbContext.CaseEditRequests
            .AsNoTracking()

            .Where(e => e.EditRequestId == id)

            .Select(e => new ManagerEditRequestDetailsDto
            {
                // Request information

                EditRequestId = e.EditRequestId,

                CaseId = e.CaseId,

                CurrentCaseTitle =
                    e.Case.CurrentPublishedRevision != null
                        ? e.Case.CurrentPublishedRevision.Title
                        : e.BaseRevision.Title,

                ProposedTitle =
                    e.ProposedRevision.Title,


                // Revision information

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


                // Request status

                Status = e.Status.ToString(),

                IsOutdated =
                    e.Status == CaseEditRequestStatus.Pending &&
                    e.BaseRevisionId !=
                        e.Case.CurrentPublishedRevisionId,

                SubmittedAtUtc =
                    e.SubmittedAtUtc,

                ReviewedAtUtc =
                    e.ReviewedAtUtc,

                DecisionNote =
                    e.DecisionNote,


                // Original case author

                AuthorUserId =
                    e.Case.AuthorUserId,

                AuthorName =
                    e.Case.Author.FullName,

                AuthorEmail =
                    e.Case.Author.Email,


                // Requester information

                RequestedByUserId =
                    e.RequestedByUserId,

                RequestedByName =
                    e.RequestedBy.FullName,

                RequestedByEmail =
                    e.RequestedBy.Email,


                // Proposed ERP module

                ModuleId =
                    e.ProposedRevision.ModuleId,

                ModuleName =
                    e.ProposedRevision.Module.Name,

                ModuleArabicName =
                    e.ProposedRevision.Module.ArabicName,


                // Reviewing manager

                ReviewedByUserId =
                    e.ReviewedByUserId,

                ReviewedByName =
                    e.ReviewedBy != null
                        ? e.ReviewedBy.FullName
                        : null,

                ReviewedByEmail =
                    e.ReviewedBy != null
                        ? e.ReviewedBy.Email
                        : null,


                // Base revision contributor

                BaseSubmittedByUserId =
                    e.BaseRevision.SubmittedByUserId,

                BaseSubmittedByName =
                    e.BaseRevision.SubmittedBy.FullName,

                BaseSubmittedByEmail =
                    e.BaseRevision.SubmittedBy.Email,


                // Current revision contributor

                CurrentSubmittedByUserId =
                    e.Case.CurrentPublishedRevision != null
                        ? e.Case.CurrentPublishedRevision
                            .SubmittedByUserId
                        : string.Empty,

                CurrentSubmittedByName =
                    e.Case.CurrentPublishedRevision != null
                        ? e.Case.CurrentPublishedRevision
                            .SubmittedBy.FullName
                        : string.Empty,

                CurrentSubmittedByEmail =
                    e.Case.CurrentPublishedRevision != null
                        ? e.Case.CurrentPublishedRevision
                            .SubmittedBy.Email
                        : null,


                // Available review actions

                CanApprove =
                    e.Status == CaseEditRequestStatus.Pending &&
                    e.Case.CurrentPublishedRevisionId != null &&
                    e.BaseRevisionId ==
                        e.Case.CurrentPublishedRevisionId,

                CanReject =
                    e.Status == CaseEditRequestStatus.Pending
            })

            .FirstOrDefaultAsync();


        // 3. Check whether the request exists.

        if (result == null)
        {
            return NotFound(new
            {
                Message = "Edit request not found."
            });
        }


        // 4. Verify that the case has a published revision.

        if (result.CurrentRevisionId == null ||
            result.CurrentVersionNumber == null)
        {
            return Conflict(new
            {
                Code = "CASE_REVISION_INCONSISTENT",

                Message =
                    "The case does not have a valid current published revision."
            });
        }


        // 5. Retrieve the revision snapshots.

        var baseRevision = await GetRevisionSnapshotAsync(
            result.CaseId,
            result.BaseRevisionId);

        var proposedRevision = await GetRevisionSnapshotAsync(
            result.CaseId,
            result.ProposedRevisionId);

        RevisionSnapshotDto? currentRevision;

        // Reuse a snapshot when it is already available.

        if (result.CurrentRevisionId == result.BaseRevisionId)
        {
            currentRevision = baseRevision;
        }
        else if (result.CurrentRevisionId ==
                 result.ProposedRevisionId)
        {
            currentRevision = proposedRevision;
        }
        else
        {
            currentRevision = await GetRevisionSnapshotAsync(
                result.CaseId,
                result.CurrentRevisionId.Value);
        }


        // 6. Validate revision integrity.

        if (baseRevision == null ||
            proposedRevision == null ||
            currentRevision == null ||
            baseRevision.PublishedVersionNumber == null ||
            baseRevision.PublishedAtUtc == null ||
            currentRevision.PublishedVersionNumber == null ||
            currentRevision.PublishedAtUtc == null)
        {
            return Conflict(new
            {
                Code = "CASE_REVISION_INCONSISTENT",

                Message =
                    "One or more required revision snapshots are unavailable or inconsistent."
            });
        }


        // 7. Assign complete documentation snapshots.

        result.BaseRevision = baseRevision;

        result.ProposedRevision = proposedRevision;

        result.CurrentRevision = currentRevision;


        // 8. Return the manager review details.

        return Ok(result);
    }

    // =====================================================
    // SHARED REVISION SNAPSHOT RETRIEVAL
    // =====================================================

    /// <summary>
    /// Retrieves a complete revision snapshot, including
    /// keywords, related cases and attachment metadata.
    ///
    /// Supports published and unpublished revisions.
    /// Must only be called after authorization.
    /// </summary>
    private async Task<RevisionSnapshotDto?>
        GetRevisionSnapshotAsync(
            int caseId,
            int revisionId)
    {
        return await _dbContext.CaseRevisions
            .AsNoTracking()

            .Where(r =>
                r.CaseId == caseId &&
                r.RevisionId == revisionId)

            .Select(r => new RevisionSnapshotDto
            {
                // Revision information

                RevisionId =
                    r.RevisionId,

                PublishedVersionNumber =
                    r.PublishedVersionNumber,

                PublishedAtUtc =
                    r.PublishedAtUtc,

                SubmittedAtUtc =
                    r.SubmittedAtUtc,


                // Module information

                ModuleId =
                    r.ModuleId,

                ModuleName =
                    r.Module.Name,

                ModuleArabicName =
                    r.Module.ArabicName,


                // Complete documentation

                Title =
                    r.Title,

                ProblemDescription =
                    r.ProblemDescription,

                ErrorMessage =
                    r.ErrorMessage,

                RootCause =
                    r.RootCause,

                TroubleshootingSteps =
                    r.TroubleshootingSteps,

                Solution =
                    r.Solution,

                VerificationSteps =
                    r.VerificationSteps,

                SqlScript =
                    r.SqlScript,

                CodeExplanation =
                    r.CodeExplanation,

                ErpVersion =
                    r.ErpVersion,

                WarningsAndRisks =
                    r.WarningsAndRisks,


                // Keywords

                Keywords =
                    r.Keywords
                        .OrderBy(k => k.NormalizedKeyword)

                        .Select(k =>
                            k.DisplayKeyword ??
                            k.NormalizedKeyword)

                        .ToList(),


                // Related published cases

                RelatedCases =
                    r.RelatedCases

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
                            CaseId =
                                rc.RelatedCaseId,

                            Title =
                                rc.RelatedCase
                                    .CurrentPublishedRevision!
                                    .Title,

                            ModuleName =
                                rc.RelatedCase
                                    .CurrentPublishedRevision!
                                    .Module.Name
                        })

                        .ToList(),


                // Attachment metadata only

                Attachments =
                    r.Attachments

                        .OrderBy(a => a.AttachmentId)

                        .Select(a => new AttachmentMetadataDto
                        {
                            AttachmentId =
                                a.AttachmentId,

                            DisplayFileName =
                                a.DisplayFileName,

                            ContentType =
                                a.ContentType,

                            SizeBytes =
                                a.SizeBytes,

                            UploadedAtUtc =
                                a.UploadedAtUtc
                        })

                        .ToList()
            })

            .AsSplitQuery()

            .FirstOrDefaultAsync();
    }


    // =====================================================
    // POST /api/manager/edit-requests/{id}/approve
    // =====================================================

    /// <summary>
    /// Approves a pending edit request and publishes
    /// its proposed revision atomically.
    /// </summary>
    [HttpPost("{id:int}/approve")]
    public async Task<IActionResult> ApproveEditRequest(
        int id,
        [FromBody] ApproveEditRequestDto request)
    {
        // 1. Validate the request ID.

        if (id <= 0)
        {
            return BadRequest(new
            {
                Message = "Invalid edit request ID."
            });
        }


        // 2. Identify the authenticated manager.

        var managerId = _userManager.GetUserId(User);

        if (string.IsNullOrWhiteSpace(managerId))
        {
            return Unauthorized();
        }


        // 3. Normalize optional feedback.

        var decisionNote =
            string.IsNullOrWhiteSpace(request.DecisionNote)
                ? null
                : request.DecisionNote.Trim();

        if (decisionNote != null &&
            decisionNote.Length > 2000)
        {
            return BadRequest(new
            {
                Message =
                    "Decision note cannot exceed 2000 characters."
            });
        }


        try
        {
            // 4. Begin a serializable transaction.

            await using var transaction =
                await _dbContext.Database
                    .BeginTransactionAsync(
                        IsolationLevel.Serializable);


            // 5. Retrieve the edit request.

            var editRequest =
                await _dbContext.CaseEditRequests
                    .FirstOrDefaultAsync(e =>
                        e.EditRequestId == id);

            if (editRequest == null)
            {
                return NotFound(new
                {
                    Message = "Edit request not found."
                });
            }


            // 6. Only pending requests can be approved.

            if (editRequest.Status !=
                CaseEditRequestStatus.Pending)
            {
                return Conflict(new
                {
                    Code = "EDIT_REQUEST_ALREADY_REVIEWED",

                    Message =
                        "This edit request has already been reviewed."
                });
            }


            // 7. Retrieve the case and its current revision.

            var targetCase = await _dbContext.Cases

                .Include(c =>
                    c.CurrentPublishedRevision)

                .FirstOrDefaultAsync(c =>
                    c.CaseId == editRequest.CaseId);

            if (targetCase == null ||
                targetCase.CurrentPublishedRevisionId == null ||
                targetCase.CurrentPublishedRevision == null)
            {
                return Conflict(new
                {
                    Code = "CASE_REVISION_INCONSISTENT",

                    Message =
                        "The case does not have a valid current published revision."
                });
            }

            var currentRevision =
                targetCase.CurrentPublishedRevision;

            if (currentRevision.PublishedVersionNumber == null ||
                currentRevision.PublishedAtUtc == null)
            {
                return Conflict(new
                {
                    Code = "CASE_REVISION_INCONSISTENT",

                    Message =
                        "The current revision is not validly published."
                });
            }


            // 8. Prevent approval of outdated proposals.

            if (editRequest.BaseRevisionId !=
                targetCase.CurrentPublishedRevisionId)
            {
                return Conflict(new
                {
                    Code = "EDIT_REQUEST_OUTDATED",

                    Message =
                        "The case has changed since this proposal was submitted. Reject the outdated request with feedback.",

                    BaseRevisionId =
                        editRequest.BaseRevisionId,

                    CurrentRevisionId =
                        targetCase.CurrentPublishedRevisionId
                });
            }


            // 9. Retrieve the proposed revision.

            var proposedRevision =
                await _dbContext.CaseRevisions

                    .Include(r => r.Module)

                    .FirstOrDefaultAsync(r =>
                        r.RevisionId ==
                            editRequest.ProposedRevisionId &&

                        r.CaseId ==
                            targetCase.CaseId);

            if (proposedRevision == null)
            {
                return Conflict(new
                {
                    Code = "CASE_REVISION_INCONSISTENT",

                    Message =
                        "The proposed revision could not be found."
                });
            }


            // 10. Ensure the proposal is unpublished.

            if (proposedRevision.PublishedVersionNumber != null ||
                proposedRevision.PublishedAtUtc != null)
            {
                return Conflict(new
                {
                    Code = "PROPOSED_REVISION_ALREADY_PUBLISHED",

                    Message =
                        "The proposed revision has already been published."
                });
            }


            // 11. Verify that the selected module
            // is still active.

            if (!proposedRevision.Module.IsActive)
            {
                return Conflict(new
                {
                    Code = "MODULE_INACTIVE",

                    Message =
                        "The proposed ERP module is no longer active."
                });
            }


            // 12. Calculate the next published version.

            if (currentRevision.PublishedVersionNumber.Value ==
                int.MaxValue)
            {
                return Conflict(new
                {
                    Code = "REVISION_VERSION_LIMIT",

                    Message =
                        "The case has reached its revision version limit."
                });
            }

            var nextVersion =
                currentRevision.PublishedVersionNumber.Value + 1;

            var now = DateTime.UtcNow;


            // 13. Publish the existing proposed revision.
            //
            // Do not modify its documentation content,
            // original contributor or submission timestamp.

            proposedRevision.PublishedVersionNumber =
                nextVersion;

            proposedRevision.PublishedAtUtc =
                now;


            // 14. Advance the case's current revision.
            //
            // Original case ownership remains unchanged.

            targetCase.CurrentPublishedRevisionId =
                proposedRevision.RevisionId;

            targetCase.CurrentPublishedRevision =
                proposedRevision;


            // 15. Conditionally approve the request.
            //
            // A request can transition from Pending
            // only once.

            var affectedRows =
                await _dbContext.CaseEditRequests

                    .Where(e =>
                        e.EditRequestId == id &&

                        e.Status ==
                            CaseEditRequestStatus.Pending)

                    .ExecuteUpdateAsync(setters => setters

                        .SetProperty(
                            e => e.Status,
                            CaseEditRequestStatus.Approved)

                        .SetProperty(
                            e => e.ReviewedByUserId,
                            managerId)

                        .SetProperty(
                            e => e.ReviewedAtUtc,
                            (DateTime?)now)

                        .SetProperty(
                            e => e.DecisionNote,
                            decisionNote));

            if (affectedRows != 1)
            {
                await transaction.RollbackAsync();

                return Conflict(new
                {
                    Code = "EDIT_REQUEST_ALREADY_REVIEWED",

                    Message =
                        "Another manager has already reviewed this request."
                });
            }

            // ExecuteUpdateAsync bypasses the change tracker.
            // Detach the original tracked request.

            _dbContext.Entry(editRequest).State =
                EntityState.Detached;


            // 16. Notify the employee who submitted
            // the proposal.

            var notification = new Notification
            {
                RecipientUserId =
                    editRequest.RequestedByUserId,

                Type =
                    NotificationType.EditRequestApproved,

                EditRequestId =
                    editRequest.EditRequestId,

                RevisionId = null,

                CreatedAtUtc = now,

                ReadAtUtc = null
            };

            _dbContext.Notifications.Add(notification);


            // 17. Record the approval in the audit log.

            _dbContext.AuditLogs.Add(new AuditLog
            {
                ActorUserId = managerId,

                Action = "EditRequestApproved",

                TargetType = "CaseEditRequest",

                TargetId =
                    editRequest.EditRequestId.ToString(),

                Outcome = "Success",

                OccurredAtUtc = now,

                Metadata =
                    $"CaseId={targetCase.CaseId}; " +
                    $"PublishedRevisionId={proposedRevision.RevisionId}; " +
                    $"PublishedVersionNumber={nextVersion}"
            });


            // 18. Save and commit all changes.

            await _dbContext.SaveChangesAsync();

            await transaction.CommitAsync();


            // 19. Return the successful decision.

            return Ok(new EditRequestDecisionResponseDto
            {
                EditRequestId =
                    editRequest.EditRequestId,

                CaseId =
                    targetCase.CaseId,

                Status =
                    CaseEditRequestStatus.Approved.ToString(),

                BaseRevisionId =
                    editRequest.BaseRevisionId,

                ProposedRevisionId =
                    proposedRevision.RevisionId,

                CurrentRevisionId =
                    proposedRevision.RevisionId,

                CurrentVersionNumber =
                    nextVersion,

                PublishedRevisionId =
                    proposedRevision.RevisionId,

                PublishedVersionNumber =
                    nextVersion,

                PublishedAtUtc =
                    now,

                ReviewedAtUtc =
                    now,

                DecisionNote =
                    decisionNote,

                NotificationId =
                    notification.NotificationId,

                Message =
                    "Edit request approved and revision published successfully."
            });
        }


        // 20. Handle optimistic concurrency conflicts.

        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new
            {
                Code = "CONCURRENT_OPERATION_CONFLICT",

                Message =
                    "The case changed during approval. Reload the request and try again."
            });
        }


        // 21. Handle SQL Server deadlocks.

        catch (Exception ex)
            when (HasSqlError(ex, 1205))
        {
            return Conflict(new
            {
                Code = "CONCURRENT_OPERATION_CONFLICT",

                Message =
                    "Another operation conflicted with this approval. Reload the request and try again."
            });
        }


        // 22. Handle database uniqueness conflicts.

        catch (Exception ex)
            when (HasSqlError(ex, 2601, 2627))
        {
            return Conflict(new
            {
                Code = "DATABASE_RECORD_CONFLICT",

                Message =
                    "The approval conflicts with an existing database record. Reload the request before retrying."
            });
        }
    }

    // =====================================================
    // POST /api/manager/edit-requests/{id}/reject
    // =====================================================

    /// <summary>
    /// Rejects a pending edit request with mandatory feedback.
    /// Preserves the proposed revision without publishing it.
    /// </summary>
    [HttpPost("{id:int}/reject")]
    public async Task<IActionResult> RejectEditRequest(
        int id,
        [FromBody] RejectEditRequestDto request)
    {
        // 1. Validate the request ID.

        if (id <= 0)
        {
            return BadRequest(new
            {
                Message = "Invalid edit request ID."
            });
        }


        // 2. Identify the authenticated manager.

        var managerId = _userManager.GetUserId(User);

        if (string.IsNullOrWhiteSpace(managerId))
        {
            return Unauthorized();
        }


        // 3. Validate and normalize rejection feedback.

        if (string.IsNullOrWhiteSpace(request.DecisionNote))
        {
            return BadRequest(new
            {
                Message =
                    "A decision note is required when rejecting an edit request."
            });
        }

        var decisionNote = request.DecisionNote.Trim();

        if (decisionNote.Length > 2000)
        {
            return BadRequest(new
            {
                Message =
                    "Decision note cannot exceed 2000 characters."
            });
        }


        try
        {
            // 4. Begin a serializable transaction.

            await using var transaction =
                await _dbContext.Database
                    .BeginTransactionAsync(
                        IsolationLevel.Serializable);


            // 5. Retrieve the edit request.

            var editRequest =
                await _dbContext.CaseEditRequests
                    .AsNoTracking()
                    .FirstOrDefaultAsync(e =>
                        e.EditRequestId == id);

            if (editRequest == null)
            {
                return NotFound(new
                {
                    Message = "Edit request not found."
                });
            }


            // 6. Only pending requests can be rejected.

            if (editRequest.Status !=
                CaseEditRequestStatus.Pending)
            {
                return Conflict(new
                {
                    Code = "EDIT_REQUEST_ALREADY_REVIEWED",

                    Message =
                        "This edit request has already been reviewed."
                });
            }


            // 7. Retrieve the case and its current revision.

            var targetCase = await _dbContext.Cases
                .AsNoTracking()

                .Include(c =>
                    c.CurrentPublishedRevision)

                .FirstOrDefaultAsync(c =>
                    c.CaseId == editRequest.CaseId);

            if (targetCase == null ||
                targetCase.CurrentPublishedRevisionId == null ||
                targetCase.CurrentPublishedRevision == null)
            {
                return Conflict(new
                {
                    Code = "CASE_REVISION_INCONSISTENT",

                    Message =
                        "The case does not have a valid current published revision."
                });
            }

            var currentRevision =
                targetCase.CurrentPublishedRevision;

            if (currentRevision.PublishedVersionNumber == null ||
                currentRevision.PublishedAtUtc == null)
            {
                return Conflict(new
                {
                    Code = "CASE_REVISION_INCONSISTENT",

                    Message =
                        "The current revision is not validly published."
                });
            }


            // 8. Retrieve the proposed revision.

            var proposedRevision =
                await _dbContext.CaseRevisions
                    .AsNoTracking()

                    .FirstOrDefaultAsync(r =>
                        r.RevisionId ==
                            editRequest.ProposedRevisionId &&

                        r.CaseId ==
                            targetCase.CaseId);

            if (proposedRevision == null)
            {
                return Conflict(new
                {
                    Code = "CASE_REVISION_INCONSISTENT",

                    Message =
                        "The proposed revision could not be found."
                });
            }


            // 9. Ensure the proposal is unpublished.

            if (proposedRevision.PublishedVersionNumber != null ||
                proposedRevision.PublishedAtUtc != null)
            {
                return Conflict(new
                {
                    Code = "PROPOSED_REVISION_ALREADY_PUBLISHED",

                    Message =
                        "The proposed revision has already been published."
                });
            }


            // 10. Determine whether the request was outdated.
            //
            // Outdated requests CAN be rejected.

            var wasOutdated =
                editRequest.BaseRevisionId !=
                    targetCase.CurrentPublishedRevisionId;

            var now = DateTime.UtcNow;


            // 11. Conditionally reject the request.
            //
            // Prevent multiple managers from processing
            // the same request more than once.

            var affectedRows =
                await _dbContext.CaseEditRequests

                    .Where(e =>
                        e.EditRequestId == id &&

                        e.Status ==
                            CaseEditRequestStatus.Pending)

                    .ExecuteUpdateAsync(setters => setters

                        .SetProperty(
                            e => e.Status,
                            CaseEditRequestStatus.Rejected)

                        .SetProperty(
                            e => e.ReviewedByUserId,
                            managerId)

                        .SetProperty(
                            e => e.ReviewedAtUtc,
                            (DateTime?)now)

                        .SetProperty(
                            e => e.DecisionNote,
                            decisionNote));

            if (affectedRows != 1)
            {
                await transaction.RollbackAsync();

                return Conflict(new
                {
                    Code = "EDIT_REQUEST_ALREADY_REVIEWED",

                    Message =
                        "Another manager has already reviewed this request."
                });
            }


            // 12. Notify the employee who submitted
            // the rejected proposal.

            var notification = new Notification
            {
                RecipientUserId =
                    editRequest.RequestedByUserId,

                Type =
                    NotificationType.EditRequestRejected,

                EditRequestId =
                    editRequest.EditRequestId,

                RevisionId = null,

                CreatedAtUtc = now,

                ReadAtUtc = null
            };

            _dbContext.Notifications.Add(notification);


            // 13. Record the rejection in the audit log.

            _dbContext.AuditLogs.Add(new AuditLog
            {
                ActorUserId = managerId,

                Action = "EditRequestRejected",

                TargetType = "CaseEditRequest",

                TargetId =
                    editRequest.EditRequestId.ToString(),

                Outcome = "Success",

                OccurredAtUtc = now,

                Metadata =
                    $"CaseId={targetCase.CaseId}; " +
                    $"ProposedRevisionId={proposedRevision.RevisionId}; " +
                    $"CurrentRevisionId={currentRevision.RevisionId}; " +
                    $"WasOutdated={wasOutdated}"
            });


            // 14. Save and commit all changes.
            //
            // No case or revision content is modified.

            await _dbContext.SaveChangesAsync();

            await transaction.CommitAsync();


            // 15. Return the successful decision.

            return Ok(new EditRequestDecisionResponseDto
            {
                EditRequestId =
                    editRequest.EditRequestId,

                CaseId =
                    targetCase.CaseId,

                Status =
                    CaseEditRequestStatus.Rejected.ToString(),

                BaseRevisionId =
                    editRequest.BaseRevisionId,

                ProposedRevisionId =
                    proposedRevision.RevisionId,

                CurrentRevisionId =
                    currentRevision.RevisionId,

                CurrentVersionNumber =
                    currentRevision.PublishedVersionNumber.Value,

                PublishedRevisionId = null,

                PublishedVersionNumber = null,

                PublishedAtUtc = null,

                ReviewedAtUtc = now,

                DecisionNote = decisionNote,

                NotificationId =
                    notification.NotificationId,

                Message =
                    "Edit request rejected successfully."
            });
        }


        // 16. Handle optimistic concurrency conflicts.

        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new
            {
                Code = "CONCURRENT_OPERATION_CONFLICT",

                Message =
                    "Another operation conflicted with this rejection. Reload the request and try again."
            });
        }


        // 17. Handle SQL Server deadlocks.

        catch (Exception ex)
            when (HasSqlError(ex, 1205))
        {
            return Conflict(new
            {
                Code = "CONCURRENT_OPERATION_CONFLICT",

                Message =
                    "Another operation conflicted with this rejection. Reload the request and try again."
            });
        }


        // 18. Handle database uniqueness conflicts.

        catch (Exception ex)
            when (HasSqlError(ex, 2601, 2627))
        {
            return Conflict(new
            {
                Code = "DATABASE_RECORD_CONFLICT",

                Message =
                    "The rejection conflicts with an existing database record. Reload the request before retrying."
            });
        }
    }



    // =====================================================
    // SQL SERVER ERROR DETECTION
    // =====================================================

    private static bool HasSqlError(
        Exception exception,
        params int[] errorNumbers)
    {
        Exception? current = exception;

        while (current != null)
        {
            if (current is SqlException sqlException)
            {
                foreach (SqlError error in sqlException.Errors)
                {
                    if (errorNumbers.Contains(error.Number))
                    {
                        return true;
                    }
                }
            }

            current = current.InnerException;
        }

        return false;
    }




}
