
using System.Data;
using ErpKnowledgeBase.Api.Data;
using ErpKnowledgeBase.Api.DTOs.Cases;
using ErpKnowledgeBase.Api.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using ErpKnowledgeBase.Api.Enums;

namespace ErpKnowledgeBase.Api.Controllers;

[ApiController]
[Route("api/cases")]
[Authorize(Policy = "ActiveStaffRole")]
public class CasesController : ControllerBase
{
    private readonly ApplicationDbContext _dbContext;
    private readonly UserManager<User> _userManager;

    public CasesController(
        ApplicationDbContext dbContext,
        UserManager<User> userManager)
    {
        _dbContext = dbContext;
        _userManager = userManager;
    }

    // =====================================================
    // POST /api/cases
    // =====================================================

    /// <summary>
    /// Creates a new case and publishes its first revision.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> CreateCase(
        [FromBody] CreateCaseRequestDto request)
    {
        // 1. Identify the authenticated user.

        var userId = _userManager.GetUserId(User);

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        // 2. Start the database transaction.

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                IsolationLevel.Serializable);

        try
        {
            // 3. Validate the selected ERP module.

            var moduleExists = await _dbContext.Modules
                .AnyAsync(m =>
                    m.ModuleId == request.ModuleId &&
                    m.IsActive);

            if (!moduleExists)
            {
                return BadRequest(new
                {
                    Message = "The selected module does not exist or is inactive."
                });
            }

            // 4. Validate related cases.

            var relatedCaseIds =
                request.RelatedCaseIds ?? new List<int>();

            if (relatedCaseIds.Count > 0)
            {
                var validRelatedCasesCount =
                    await _dbContext.Cases
                        .CountAsync(c =>
                            relatedCaseIds.Contains(c.CaseId) &&
                            c.CurrentPublishedRevisionId != null &&
                            c.CurrentPublishedRevision!
                                .PublishedVersionNumber != null &&
                            c.CurrentPublishedRevision!
                                .PublishedAtUtc != null);

                if (validRelatedCasesCount != relatedCaseIds.Count)
                {
                    return BadRequest(new
                    {
                        Message = "One or more related cases do not exist or are not published."
                    });
                }
            }

            var now = DateTime.UtcNow;

            // 5. Create the permanent case record.

            var newCase = new Case
            {
                AuthorUserId = userId,
                CreatedAtUtc = now,
                CurrentPublishedRevisionId = null
            };

            _dbContext.Cases.Add(newCase);

            await _dbContext.SaveChangesAsync();

            // 6. Create the first published revision.

            var revision = new CaseRevision
            {
                CaseId = newCase.CaseId,

                SubmittedByUserId = userId,
                SubmittedAtUtc = now,

                PublishedVersionNumber = 1,
                PublishedAtUtc = now,

                Title = request.Title.Trim(),
                ModuleId = request.ModuleId,

                ProblemDescription =
                    request.ProblemDescription.Trim(),

                TroubleshootingSteps =
                    request.TroubleshootingSteps.Trim(),

                Solution = request.Solution.Trim(),

                VerificationSteps =
                    request.VerificationSteps.Trim(),

                ErrorMessage =
                    NormalizeOptionalText(request.ErrorMessage),

                RootCause =
                    NormalizeOptionalText(request.RootCause),

                SqlScript =
                    NormalizeOptionalText(request.SqlScript),

                CodeExplanation =
                    NormalizeOptionalText(request.CodeExplanation),

                ErpVersion =
                    NormalizeOptionalText(request.ErpVersion),

                WarningsAndRisks =
                    NormalizeOptionalText(request.WarningsAndRisks)
            };

            // 7. Add revision keywords.

            foreach (var keyword in request.Keywords)
            {
                var displayKeyword = keyword.Trim();

                revision.Keywords.Add(
                    new CaseRevisionKeyword
                    {
                        DisplayKeyword = displayKeyword,

                        NormalizedKeyword =
                            displayKeyword.ToUpperInvariant()
                    });
            }

            // 8. Add related case references.

            foreach (var relatedCaseId in relatedCaseIds)
            {
                revision.RelatedCases.Add(
                    new CaseRevisionRelatedCase
                    {
                        RelatedCaseId = relatedCaseId
                    });
            }

            _dbContext.CaseRevisions.Add(revision);

            await _dbContext.SaveChangesAsync();

            // 9. Set the current published revision.

            newCase.CurrentPublishedRevisionId =
                revision.RevisionId;

            // 10. Record the case creation in AuditLogs.

            _dbContext.AuditLogs.Add(new AuditLog
            {
                ActorUserId = userId,

                Action = "CaseCreated",
                TargetType = "Case",
                TargetId = newCase.CaseId.ToString(),

                Outcome = "Success",
                OccurredAtUtc = now,

                Metadata =
                    $"Published initial revision " +
                    $"{revision.RevisionId}, version 1."
            });

            await _dbContext.SaveChangesAsync();

            // 11. Commit all database changes.

            await transaction.CommitAsync();

            // 12. Return the result without exposing authorship.


            return CreatedAtAction(
                nameof(GetCaseDetails),
                new { id = newCase.CaseId },
                new
                {
                    newCase.CaseId,
                    revision.RevisionId,
                    revision.Title,

                    VersionNumber =
                        revision.PublishedVersionNumber,

                    revision.PublishedAtUtc,

                    IsOwner = true,

                    Message = "Case created and published successfully."
                });
        }

        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException sqlException &&
                  sqlException.Number is 2601 or 2627)
        {
            await transaction.RollbackAsync();

            return Conflict(new
            {
                Message = "The case contains duplicate data or conflicts with an existing database record."
            });
        }
    }


    // =====================================================
    // GET /api/cases
    // =====================================================

    /// <summary>
    /// Returns a paginated list of published cases.
    /// Author information is available only to managers.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetCases(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        // 1. Validate pagination parameters.

        if (page < 1)
        {
            return BadRequest(new
            {
                Message = "Page must be greater than or equal to 1."
            });
        }

        if (pageSize < 1 || pageSize > 100)
        {
            return BadRequest(new
            {
                Message = "Page size must be between 1 and 100."
            });
        }

        // Prevent integer overflow when calculating the offset.

        var offset = ((long)page - 1) * pageSize;

        if (offset > int.MaxValue)
        {
            return BadRequest(new
            {
                Message = "The requested page is too large."
            });
        }

        // 2. Identify the authenticated user.

        var userId = _userManager.GetUserId(User);

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var isManager = User.IsInRole("Manager");

        // 3. Select only cases with a published current revision.

        var query = _dbContext.Cases
            .AsNoTracking()
            .Where(c =>
                c.CurrentPublishedRevisionId != null &&
                c.CurrentPublishedRevision!
                    .PublishedVersionNumber != null &&
                c.CurrentPublishedRevision!
                    .PublishedAtUtc != null);

        // 4. Count published cases.

        var totalCount = await query.CountAsync();

        // 5. Retrieve the requested page.

        var cases = await query
            .OrderByDescending(c =>
                c.CurrentPublishedRevision!.PublishedAtUtc)

            .ThenByDescending(c => c.CaseId)

            .Skip((int)offset)

            .Take(pageSize)

            .Select(c => new CaseListItemDto
            {
                CaseId = c.CaseId,

                RevisionId =
                    c.CurrentPublishedRevision!.RevisionId,

                Title =
                    c.CurrentPublishedRevision!.Title,

                ModuleId =
                    c.CurrentPublishedRevision!.ModuleId,

                ModuleName =
                    c.CurrentPublishedRevision!.Module.Name,

                ModuleArabicName =
                    c.CurrentPublishedRevision!.Module.ArabicName,

                ProblemSummary =
                    c.CurrentPublishedRevision!.ProblemDescription.Length > 250
                        ? c.CurrentPublishedRevision!
                            .ProblemDescription.Substring(0, 250) + "..."
                        : c.CurrentPublishedRevision!
                            .ProblemDescription,

                VersionNumber =
                    c.CurrentPublishedRevision!
                        .PublishedVersionNumber!.Value,

                CreatedAtUtc = c.CreatedAtUtc,

                PublishedAtUtc =
                    c.CurrentPublishedRevision!
                        .PublishedAtUtc!.Value,

                IsOwner = c.AuthorUserId == userId,

                Keywords =
                    c.CurrentPublishedRevision!.Keywords
                        .OrderBy(k => k.NormalizedKeyword)
                        .Select(k =>
                            k.DisplayKeyword ??
                            k.NormalizedKeyword)
                        .ToList(),

                // Only managers receive authorship information.

                AuthorUserId =
                    isManager ? c.AuthorUserId : null,

                AuthorName =
                    isManager ? c.Author.FullName : null,

                AuthorEmail =
                    isManager ? c.Author.Email : null
            })

            .ToListAsync();

        // 6. Calculate pagination information.

        var totalPages = (int)Math.Ceiling(
            totalCount / (double)pageSize);

        // 7. Return the response.

        var response = new PaginatedCasesResponseDto
        {
            Items = cases,

            Page = page,

            PageSize = pageSize,

            TotalCount = totalCount,

            TotalPages = totalPages,

            HasPreviousPage = page > 1 && totalPages > 0,

            HasNextPage = page < totalPages
        };

        return Ok(response);
    }


    // =====================================================
    // GET /api/cases/{id}
    // =====================================================

    /// <summary>
    /// Returns the complete documentation of the
    /// current published revision of a case.
    /// </summary>
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetCaseDetails(int id)
    {
        // 1. Validate the case ID.

        if (id <= 0)
        {
            return BadRequest(new
            {
                Message = "Invalid case ID."
            });
        }

        // 2. Identify the authenticated user.

        var userId = _userManager.GetUserId(User);

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var isManager = User.IsInRole("Manager");

        // 3. Retrieve the current published revision.

        var result = await _dbContext.Cases
            .AsNoTracking()

            .Where(c =>
                c.CaseId == id &&
                c.CurrentPublishedRevisionId != null &&
                c.CurrentPublishedRevision!
                    .PublishedVersionNumber != null &&
                c.CurrentPublishedRevision!
                    .PublishedAtUtc != null)

            .Select(c => new CaseDetailsDto
            {
                // Case and revision information

                CaseId = c.CaseId,

                RevisionId =
                    c.CurrentPublishedRevision!.RevisionId,

                VersionNumber =
                    c.CurrentPublishedRevision!
                        .PublishedVersionNumber!.Value,

                CreatedAtUtc = c.CreatedAtUtc,

                PublishedAtUtc =
                    c.CurrentPublishedRevision!
                        .PublishedAtUtc!.Value,

                IsOwner = c.AuthorUserId == userId,


                // Module information

                ModuleId =
                    c.CurrentPublishedRevision!.ModuleId,

                ModuleName =
                    c.CurrentPublishedRevision!.Module.Name,

                ModuleArabicName =
                    c.CurrentPublishedRevision!.Module.ArabicName,


                // Complete documentation

                Title =
                    c.CurrentPublishedRevision!.Title,

                ProblemDescription =
                    c.CurrentPublishedRevision!.ProblemDescription,

                ErrorMessage =
                    c.CurrentPublishedRevision!.ErrorMessage,

                RootCause =
                    c.CurrentPublishedRevision!.RootCause,

                TroubleshootingSteps =
                    c.CurrentPublishedRevision!.TroubleshootingSteps,

                Solution =
                    c.CurrentPublishedRevision!.Solution,

                VerificationSteps =
                    c.CurrentPublishedRevision!.VerificationSteps,

                SqlScript =
                    c.CurrentPublishedRevision!.SqlScript,

                CodeExplanation =
                    c.CurrentPublishedRevision!.CodeExplanation,

                ErpVersion =
                    c.CurrentPublishedRevision!.ErpVersion,

                WarningsAndRisks =
                    c.CurrentPublishedRevision!.WarningsAndRisks,


                // Search keywords

                Keywords =
                    c.CurrentPublishedRevision!.Keywords
                        .OrderBy(k => k.NormalizedKeyword)
                        .Select(k =>
                            k.DisplayKeyword ??
                            k.NormalizedKeyword)
                        .ToList(),


                // Related published cases

                RelatedCases =
                    c.CurrentPublishedRevision!.RelatedCases

                        .Where(rc =>
                            rc.RelatedCase.CurrentPublishedRevisionId != null &&
                            rc.RelatedCase.CurrentPublishedRevision!
                                .PublishedVersionNumber != null &&
                            rc.RelatedCase.CurrentPublishedRevision!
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


                // Attachment metadata only

                Attachments =
                    c.CurrentPublishedRevision!.Attachments

                        .OrderBy(a => a.AttachmentId)

                        .Select(a => new AttachmentMetadataDto
                        {
                            AttachmentId = a.AttachmentId,

                            DisplayFileName = a.DisplayFileName,

                            ContentType = a.ContentType,

                            SizeBytes = a.SizeBytes,

                            UploadedAtUtc = a.UploadedAtUtc
                        })
                        .ToList(),


                // Original author - managers only

                AuthorUserId =
                    isManager ? c.AuthorUserId : null,

                AuthorName =
                    isManager ? c.Author.FullName : null,

                AuthorEmail =
                    isManager ? c.Author.Email : null,


                // Current revision author - managers only

                SubmittedByUserId =
                    isManager
                        ? c.CurrentPublishedRevision!.SubmittedByUserId
                        : null,

                SubmittedByName =
                    isManager
                        ? c.CurrentPublishedRevision!.SubmittedBy.FullName
                        : null,

                SubmittedByEmail =
                    isManager
                        ? c.CurrentPublishedRevision!.SubmittedBy.Email
                        : null
            })

            .AsSplitQuery()
            .FirstOrDefaultAsync();

        // 4. Handle missing or unpublished cases.

        if (result == null)
        {
            return NotFound(new
            {
                Message = "Published case not found."
            });
        }

        // 5. Return complete case documentation.

        return Ok(result);
    }


    // =====================================================
    // PUT /api/cases/{id}
    // =====================================================

    /// <summary>
    /// Updates an owned case by publishing a new revision.
    /// Previous revisions remain unchanged.
    /// </summary>
    [HttpPut("{id:int}")]
    public async Task<IActionResult> UpdateCase(
        int id,
        [FromBody] UpdateCaseRequestDto request)
    {
        // 1. Validate the case ID.

        if (id <= 0)
        {
            return BadRequest(new
            {
                Message = "Invalid case ID."
            });
        }

        // 2. Identify the authenticated user.

        var userId = _userManager.GetUserId(User);

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        // 3. Start the database transaction.

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                IsolationLevel.Serializable);

        try
        {
            // 4. Retrieve the existing published case.
            // Tracking is required for RowVersion protection.

            var existingCase = await _dbContext.Cases
                .Include(c => c.CurrentPublishedRevision)
                .FirstOrDefaultAsync(c =>
                    c.CaseId == id &&
                    c.CurrentPublishedRevisionId != null &&
                    c.CurrentPublishedRevision!
                        .PublishedVersionNumber != null &&
                    c.CurrentPublishedRevision!
                        .PublishedAtUtc != null);

            if (existingCase == null)
            {
                return NotFound(new
                {
                    Message = "Published case not found."
                });
            }

            // 5. Verify case ownership.

            var isOwner = existingCase.AuthorUserId == userId;

            var isManager = User.IsInRole("Manager");

            var isManagerEdit = isManager && !isOwner;

            if (!isOwner && !isManager)
            {
                return StatusCode(
                    StatusCodes.Status403Forbidden,
                    new
                    {
                        Message =
                            "You can only directly edit your own cases. " +
                            "To edit another employee's case, submit an edit request."
                    });
            }
            var currentRevision =
                existingCase.CurrentPublishedRevision!;

            // 6. Reject outdated edits.

            if (request.BaseRevisionId !=
                currentRevision.RevisionId)
            {
                return Conflict(new
                {
                    Message = "This case has been updated. Reload the latest revision before editing again.",

                    CurrentRevisionId =
                        currentRevision.RevisionId,

                    CurrentVersionNumber =
                        currentRevision.PublishedVersionNumber
                });
            }

            // 7. Validate the selected module.

            var moduleExists = await _dbContext.Modules
                .AnyAsync(m =>
                    m.ModuleId == request.ModuleId &&
                    m.IsActive);

            if (!moduleExists)
            {
                return BadRequest(new
                {
                    Message = "The selected module does not exist or is inactive."
                });
            }

            // 8. Validate related cases.

            var relatedCaseIds =
                request.RelatedCaseIds ?? new List<int>();

            if (relatedCaseIds.Contains(id))
            {
                return BadRequest(new
                {
                    Message = "A case cannot reference itself as a related case."
                });
            }

            if (relatedCaseIds.Count > 0)
            {
                var validRelatedCasesCount =
                    await _dbContext.Cases.CountAsync(c =>
                        relatedCaseIds.Contains(c.CaseId) &&
                        c.CurrentPublishedRevisionId != null &&
                        c.CurrentPublishedRevision!
                            .PublishedVersionNumber != null &&
                        c.CurrentPublishedRevision!
                            .PublishedAtUtc != null);

                if (validRelatedCasesCount !=
                    relatedCaseIds.Count)
                {
                    return BadRequest(new
                    {
                        Message = "One or more related cases do not exist or are not published."
                    });
                }
            }

            var now = DateTime.UtcNow;

            var nextVersionNumber =
                currentRevision.PublishedVersionNumber!.Value + 1;

            // 9. Create a new revision.
            // Do not modify the previous revision.

            var newRevision = new CaseRevision
            {
                CaseId = existingCase.CaseId,

                SubmittedByUserId = userId,
                SubmittedAtUtc = now,

                PublishedVersionNumber = nextVersionNumber,
                PublishedAtUtc = now,

                Title = request.Title.Trim(),

                ModuleId = request.ModuleId,

                ProblemDescription =
                    request.ProblemDescription.Trim(),

                TroubleshootingSteps =
                    request.TroubleshootingSteps.Trim(),

                Solution =
                    request.Solution.Trim(),

                VerificationSteps =
                    request.VerificationSteps.Trim(),

                ErrorMessage =
                    NormalizeOptionalText(request.ErrorMessage),

                RootCause =
                    NormalizeOptionalText(request.RootCause),

                SqlScript =
                    NormalizeOptionalText(request.SqlScript),

                CodeExplanation =
                    NormalizeOptionalText(request.CodeExplanation),

                ErpVersion =
                    NormalizeOptionalText(request.ErpVersion),

                WarningsAndRisks =
                    NormalizeOptionalText(request.WarningsAndRisks)
            };

            // 10. Save the updated keywords.

            foreach (var keyword in request.Keywords)
            {
                var displayKeyword = keyword.Trim();

                newRevision.Keywords.Add(
                    new CaseRevisionKeyword
                    {
                        DisplayKeyword = displayKeyword,

                        NormalizedKeyword =
                            displayKeyword.ToUpperInvariant()
                    });
            }

            // 11. Save the updated related cases.

            foreach (var relatedCaseId in relatedCaseIds)
            {
                newRevision.RelatedCases.Add(
                    new CaseRevisionRelatedCase
                    {
                        RelatedCaseId = relatedCaseId
                    });
            }

            // 12. Insert the new revision.

            _dbContext.CaseRevisions.Add(newRevision);

            await _dbContext.SaveChangesAsync();

            // 13. Preserve attachments from the previous revision.
            // Copy directly inside SQL Server.

            await _dbContext.Database.ExecuteSqlInterpolatedAsync(
                $@"
            INSERT INTO Attachments
            (
                RevisionId,
                FileContent,
                DisplayFileName,
                ContentType,
                SizeBytes,
                UploadedByUserId,
                UploadedAtUtc,
                Checksum
            )
            SELECT
                {newRevision.RevisionId},
                FileContent,
                DisplayFileName,
                ContentType,
                SizeBytes,
                UploadedByUserId,
                UploadedAtUtc,
                Checksum
            FROM Attachments
            WHERE RevisionId = {currentRevision.RevisionId};
            ");

            // 14. Update the current published revision.
            // EF Core checks the original RowVersion.

            existingCase.CurrentPublishedRevisionId =
                newRevision.RevisionId;

            // 15. Record the update in AuditLogs.

            _dbContext.AuditLogs.Add(new AuditLog
            {
                ActorUserId = userId,

                Action = isManagerEdit
                ? "CaseUpdatedByManager"
                : "CaseUpdated",

                TargetType = "Case",

                TargetId = existingCase.CaseId.ToString(),

                Outcome = "Success",

                OccurredAtUtc = now,

                Metadata =
                    $"Previous revision: {currentRevision.RevisionId}; " +
                    $"New revision: {newRevision.RevisionId}; " +
                    $"Published version: {nextVersionNumber}."
            });

            // Notify the original author when a manager
            // directly updates someone else's case.

            if (isManagerEdit)
            {
                _dbContext.Notifications.Add(new Notification
                {
                    RecipientUserId = existingCase.AuthorUserId,

                    Type = NotificationType.CaseUpdatedByManager,

                    EditRequestId = null,

                    RevisionId = newRevision.RevisionId,

                    CreatedAtUtc = now,

                    ReadAtUtc = null
                });
            }

            await _dbContext.SaveChangesAsync();

            // 16. Commit the complete update.

            await transaction.CommitAsync();

            return Ok(new
            {
                existingCase.CaseId,

                PreviousRevisionId =
                    currentRevision.RevisionId,

                newRevision.RevisionId,

                newRevision.Title,

                VersionNumber = nextVersionNumber,

                newRevision.PublishedAtUtc,

                IsOwner = isOwner,

                Message = "Case updated and new revision published successfully."
            });
        }

        // Handle optimistic concurrency conflicts.

        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync();

            return Conflict(new
            {
                Message = "The case was modified by another request. Reload the case and try again."
            });
        }

        // Handle duplicate database records and unique constraints.

        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException sqlException &&
                  sqlException.Number is 2601 or 2627)
        {
            await transaction.RollbackAsync();

            return Conflict(new
            {
                Message = "The update conflicts with an existing database record. Reload the case and try again."
            });
        }

        // Handle SQL Server concurrency deadlocks.

        catch (Exception ex)
            when (
                ex is SqlException { Number: 1205 } ||
                ex.InnerException is SqlException { Number: 1205 })
        {
            // SQL Server has already rolled back
            // the deadlock victim's transaction.

            return Conflict(new
            {
                Message = "A concurrent operation interrupted the update. Reload the case and try again."
            });
        }
    }




    // =====================================================
    // HELPER METHODS
    // =====================================================

    private static string? NormalizeOptionalText(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? null
            : value.Trim();
    }
}
