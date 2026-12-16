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
using ErpKnowledgeBase.Api.DTOs.EditRequests;
using ErpKnowledgeBase.Api.Services.Search;
using ErpKnowledgeBase.Api.Services.Search.Models;
using System.Text.Json;
using ErpKnowledgeBase.Api.DTOs.Attachments;
using ErpKnowledgeBase.Api.Services.Attachments;
using ErpKnowledgeBase.Api.Services.Attachments.Models;

namespace ErpKnowledgeBase.Api.Controllers;

[ApiController]
[Route("api/cases")]
[Authorize(Policy = "ActiveStaffRole")]

public class CasesController : ControllerBase
{
    private readonly ApplicationDbContext _dbContext;

    private readonly UserManager<User> _userManager;

    private readonly SearchQueryExpansionService
        _searchQueryExpansionService;

    private readonly CaseSearchService
        _caseSearchService;

    private readonly AttachmentValidationService
        _attachmentValidationService;


    public CasesController(
        ApplicationDbContext dbContext,
        UserManager<User> userManager,
        SearchQueryExpansionService searchQueryExpansionService,
        CaseSearchService caseSearchService,
        AttachmentValidationService attachmentValidationService)
    {
        _dbContext = dbContext;

        _userManager = userManager;

        _searchQueryExpansionService =
            searchQueryExpansionService;

        _caseSearchService =
            caseSearchService;

        _attachmentValidationService =
            attachmentValidationService;
    }



    // =====================================================
    // POST /api/cases
    // =====================================================

    /// <summary>
    /// Creates a new case without uploaded attachments.
    /// </summary>
    [HttpPost]
    [Consumes("application/json")]
    public Task<IActionResult> CreateCase(
        [FromBody] CreateCaseRequestDto request)
    {
        return CreateCaseInternalAsync(
            request,
            Array.Empty<ValidatedAttachment>());
    }

    /// <summary>
    /// Creates a new case together with uploaded attachments.
    /// </summary>
    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(AttachmentRules.MaxRequestSizeBytes)]
    [RequestFormLimits(
        MultipartBodyLengthLimit =
            AttachmentRules.MaxRequestSizeBytes)]
    public async Task<IActionResult> CreateCaseWithAttachments(
        [FromForm] MultipartCaseRequestDto request,
        CancellationToken cancellationToken)
    {
        CreateCaseRequestDto? documentation;

        try
        {
            documentation =
                JsonSerializer.Deserialize<CreateCaseRequestDto>(
                    request.Documentation,
                    new JsonSerializerOptions(
                        JsonSerializerDefaults.Web));
        }
        catch (JsonException)
        {
            return BadRequest(new
            {
                Message = "Invalid documentation JSON."
            });
        }


        if (documentation == null)
        {
            return BadRequest(new
            {
                Message = "Documentation is required."
            });
        }


        // Validate the deserialized documentation
        // using the existing case DTO validation rules.

        if (!TryValidateModel(
            documentation,
            nameof(request.Documentation)))
        {
            return ValidationProblem(ModelState);
        }


        List<ValidatedAttachment> attachments;

        try
        {
            attachments =
                await _attachmentValidationService.ValidateAsync(
                    request.Files,
                    cancellationToken);
        }
        catch (AttachmentValidationException exception)
        {
            return BadRequest(new
            {
                Code = "INVALID_ATTACHMENT",
                Message = exception.Message
            });
        }


        // Use the same case creation transaction
        // as the ordinary JSON endpoint.

        return await CreateCaseInternalAsync(
            documentation,
            attachments);
    }

    private async Task<IActionResult> CreateCaseInternalAsync(
        CreateCaseRequestDto request,
        IReadOnlyCollection<ValidatedAttachment> attachments)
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

            // 8.1. Add validated attachments to the revision.
            foreach (var attachment in attachments)
            {
                revision.Attachments.Add(new Attachment
                {
                    DisplayFileName = attachment.DisplayFileName,
                    ContentType = attachment.ContentType,
                    FileContent = attachment.FileContent,
                    SizeBytes = attachment.SizeBytes,
                    Checksum = attachment.Checksum,
                    UploadedByUserId = userId,
                    UploadedAtUtc = now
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
                    $"{revision.RevisionId}, version 1. " +
                    $"Attachments: {attachments.Count}."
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

                    AttachmentCount = attachments.Count,

                    Message = "Case created and published successfully."
                });
        }

        // SQL Server already rolls back a deadlock victim's transaction.
        catch (Exception ex)
            when (HasSqlError(ex, 1205))
        {
            return Conflict(new
            {
                Code = "CONCURRENT_OPERATION_CONFLICT",
                Message = "A concurrent operation interrupted case creation. Try again."
            });
        }

        catch (Exception ex)
            when (HasSqlError(ex, 2601, 2627))
        {
            await transaction.RollbackAsync();

            return Conflict(new
            {
                Code = "DATABASE_RECORD_CONFLICT",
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
        [FromQuery] CaseSearchRequestDto request,
        CancellationToken cancellationToken)
    {
        // =================================================
        // 1. Identify the authenticated user.
        // =================================================

        var userId = _userManager.GetUserId(User);

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var isManager = User.IsInRole("Manager");


        // =================================================
        // 2. Validate and expand the search query.
        // =================================================

        ExpandedSearchQuery expandedQuery;

        try
        {
            expandedQuery =
                await _searchQueryExpansionService.ExpandAsync(
                    request.Search,
                    cancellationToken);
        }
        catch (ArgumentException exception)
            when (exception.ParamName == "search")
        {
            return BadRequest(new
            {
                Message = exception.Message
            });
        }

        var hasSearchTerms = expandedQuery.HasSearchTerms;

        var sortBy = CaseSearchSort.Resolve(
            request.SortBy,
            hasSearchTerms);

        // =================================================
        // 3. Calculate pagination offset.
        // =================================================

        var offset =
            ((long)request.Page - 1) * request.PageSize;

        if (offset < 0 || offset > int.MaxValue)
        {
            return BadRequest(new
            {
                Message = "The requested page is too large."
            });
        }
        // =================================================
        // 4. Select current published cases only.
        // =================================================
        var query = _dbContext.Cases

            .AsNoTracking()

            .Where(c =>
                c.CurrentPublishedRevisionId != null &&

                c.CurrentPublishedRevision!
                    .PublishedVersionNumber != null &&

                c.CurrentPublishedRevision!
                    .PublishedAtUtc != null);


        // =================================================
        // 5. Apply module and ERP version filters.
        // =================================================

        query = _caseSearchService.ApplyFilters(
            query,
            request);


        // =================================================
        // 6. Apply bilingual documentation search.
        // =================================================

        query = _caseSearchService.ApplySearch(
            query,
            expandedQuery);


        // =================================================
        // 7. Count matching cases before pagination.
        // =================================================

        var totalCount = await query.CountAsync(
            cancellationToken);


        // =================================================
        // 8. Apply relevance scoring and sorting.
        // =================================================

        var rankedQuery =
            CaseRelevanceService.ApplyRanking(
                query,
                expandedQuery);


        IOrderedQueryable<RankedCase> orderedQuery;

        switch (sortBy)
        {
            case CaseSearchSort.Relevance:

                orderedQuery = rankedQuery

                    .OrderByDescending(r => r.Score)

                    .ThenByDescending(r =>
                        r.Case.CurrentPublishedRevision!
                            .PublishedAtUtc)

                    .ThenByDescending(r => r.Case.CaseId);

                break;


            case CaseSearchSort.Oldest:

                orderedQuery = rankedQuery

                    .OrderBy(r =>
                        r.Case.CurrentPublishedRevision!
                            .PublishedAtUtc)

                    .ThenBy(r => r.Case.CaseId);

                break;


            case CaseSearchSort.Title:

                orderedQuery = rankedQuery

                    .OrderBy(r =>
                        r.Case.CurrentPublishedRevision!.Title)

                    .ThenBy(r => r.Case.CaseId);

                break;


            default:

                orderedQuery = rankedQuery

                    .OrderByDescending(r =>
                        r.Case.CurrentPublishedRevision!
                            .PublishedAtUtc)

                    .ThenByDescending(r => r.Case.CaseId);

                break;
        }



        // =================================================
        // 9. Retrieve the requested page of ranked cases.
        // =================================================

        var cases = await orderedQuery

            .Skip((int)offset)

            .Take(request.PageSize)

            .Select(r => new CaseListItemDto
            {
                CaseId = r.Case.CaseId,

                RevisionId =
                    r.Case.CurrentPublishedRevision!.RevisionId,

                Title =
                    r.Case.CurrentPublishedRevision!.Title,

                ModuleId =
                    r.Case.CurrentPublishedRevision!.ModuleId,

                ModuleName =
                    r.Case.CurrentPublishedRevision!.Module.Name,

                ModuleArabicName =
                    r.Case.CurrentPublishedRevision!.Module.ArabicName,

                ProblemSummary =
                    r.Case.CurrentPublishedRevision!
                        .ProblemDescription.Length > 250

                    ? r.Case.CurrentPublishedRevision!
                        .ProblemDescription.Substring(0, 250) + "..."

                    : r.Case.CurrentPublishedRevision!
                        .ProblemDescription,

                VersionNumber =
                    r.Case.CurrentPublishedRevision!
                        .PublishedVersionNumber!.Value,

                CreatedAtUtc =
                    r.Case.CreatedAtUtc,

                PublishedAtUtc =
                    r.Case.CurrentPublishedRevision!
                        .PublishedAtUtc!.Value,

                IsOwner =
                    r.Case.AuthorUserId == userId,

                Keywords =
                    r.Case.CurrentPublishedRevision!.Keywords

                        .OrderBy(k => k.NormalizedKeyword)

                        .Select(k =>
                            k.DisplayKeyword ??
                            k.NormalizedKeyword)

                        .ToList(),


                // Return relevance only when search is applied.

                RelevanceScore =
                    hasSearchTerms ? (decimal?)r.Score : null,


                // Preserve manager-only authorship information.

                AuthorUserId =
                    isManager ? r.Case.AuthorUserId : null,

                AuthorName =
                    isManager ? r.Case.Author.FullName : null,

                AuthorEmail =
                    isManager ? r.Case.Author.Email : null
            })

            .ToListAsync(cancellationToken);


        // =================================================
        // 10. Calculate pagination metadata.
        // =================================================

        var totalPages = (int)Math.Ceiling(
            totalCount / (double)request.PageSize);


        // =================================================
        // 11. Return search results.
        // =================================================

        var response = new PaginatedCasesResponseDto
        {
            Items = cases,

            Page = request.Page,

            PageSize = request.PageSize,

            TotalCount = totalCount,

            TotalPages = totalPages,

            HasPreviousPage =
                request.Page > 1 && totalPages > 0,

            HasNextPage =
                request.Page < totalPages,

            Search = request.Search?.Trim(),

            ModuleId = request.ModuleId,

            ErpVersion = request.ErpVersion?.Trim(),

            SortBy = sortBy,

            IsSearchApplied = hasSearchTerms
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
    /// Updates an owned case or an eligible case as a manager by publishing a new revision.
    /// Previous revisions remain unchanged.
    /// </summary>
    [HttpPut("{id:int}")]
    [Consumes("application/json")]
    public Task<IActionResult> UpdateCase(
        int id,
        [FromBody] UpdateCaseRequestDto request)
    {
        return UpdateCaseInternalAsync(
            id, request, Array.Empty<ValidatedAttachment>());
    }

    [HttpPut("{id:int}")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(AttachmentRules.MaxRequestSizeBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = AttachmentRules.MaxRequestSizeBytes)]
    public async Task<IActionResult> UpdateCaseWithAttachments(
        int id,
        [FromForm] MultipartCaseRequestDto request,
        CancellationToken cancellationToken)
    {
        UpdateCaseRequestDto? documentation;
        try
        {
            documentation = JsonSerializer.Deserialize<UpdateCaseRequestDto>(
                request.Documentation,
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
        }
        catch (JsonException)
        {
            return BadRequest(new { Message = "Invalid documentation JSON." });
        }

        if (documentation == null)
            return BadRequest(new { Message = "Documentation is required." });

        if (!TryValidateModel(documentation, nameof(request.Documentation)))
            return ValidationProblem(ModelState);

        List<ValidatedAttachment> attachments;
        try
        {
            attachments = await _attachmentValidationService.ValidateAsync(
                request.Files, cancellationToken);
        }
        catch (AttachmentValidationException exception)
        {
            return BadRequest(new { Code = "INVALID_ATTACHMENT", Message = exception.Message });
        }

        return await UpdateCaseInternalAsync(id, documentation, attachments);
    }

    private async Task<IActionResult> UpdateCaseInternalAsync(
        int id,
        UpdateCaseRequestDto request,
        IReadOnlyCollection<ValidatedAttachment> attachments)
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


            // Prevent managers from directly editing another
            // user's case while an edit request is pending.
            // Original case owners retain direct editing rights.

            if (isManagerEdit)
            {
                var pendingRequest = await _dbContext.CaseEditRequests
                    .Where(e =>
                        e.CaseId == id &&
                        e.Status == CaseEditRequestStatus.Pending)
                    .Select(e => new
                    {
                        e.EditRequestId
                    })
                    .FirstOrDefaultAsync();

                if (pendingRequest != null)
                {
                    return Conflict(new
                    {
                        Code = "CASE_EDIT_REQUEST_PENDING",

                        Message =
                            "This case has an edit request awaiting review. " +
                            "Please approve or reject the existing request " +
                            "before directly editing this case.",

                        PendingEditRequestId =
                            pendingRequest.EditRequestId
                    });
                }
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

            // Validate the final attachment selection against the current base revision.
            var selectedIds = request.RetainedAttachmentIds;
            if (selectedIds != null &&
                (selectedIds.Count > AttachmentRules.MaxAttachmentsPerRevision ||
                 selectedIds.Any(x => x <= 0) ||
                 selectedIds.Distinct().Count() != selectedIds.Count))
            {
                return BadRequest(new
                {
                    Code = "INVALID_ATTACHMENT_SELECTION",
                    Message = "Retained attachment IDs must be unique, positive and within the attachment limit."
                });
            }

            var retainedQuery = _dbContext.Attachments.AsNoTracking()
                .Where(x => x.RevisionId == currentRevision.RevisionId);

            if (selectedIds != null)
            {
                retainedQuery = selectedIds.Count == 0
                    ? retainedQuery.Where(x => false)
                    : retainedQuery.Where(x => selectedIds.Contains(x.AttachmentId));
            }

            var retained = await retainedQuery
                .Select(x => new { x.AttachmentId, x.SizeBytes })
                .Take(AttachmentRules.MaxAttachmentsPerRevision + 1)
                .ToListAsync();

            if (selectedIds != null && retained.Count != selectedIds.Count)
            {
                return BadRequest(new
                {
                    Code = "INVALID_ATTACHMENT_SELECTION",
                    Message = "Every retained attachment must belong to the current base revision."
                });
            }

            var attachmentCount = retained.Count + attachments.Count;
            if (attachmentCount > AttachmentRules.MaxAttachmentsPerRevision ||
                retained.Any(x => x.SizeBytes <= 0 || x.SizeBytes > AttachmentRules.MaxFileSizeBytes) ||
                retained.Sum(x => x.SizeBytes) + attachments.Sum(x => x.SizeBytes) > AttachmentRules.MaxTotalSizeBytes)
            {
                return BadRequest(new
                {
                    Code = "INVALID_ATTACHMENT",
                    Message = "The final revision exceeds the permitted attachment count or size limits."
                });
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

            // Add newly uploaded files to the new revision only.
            foreach (var attachment in attachments)
            {
                newRevision.Attachments.Add(new Attachment
                {
                    DisplayFileName = attachment.DisplayFileName,
                    ContentType = attachment.ContentType,
                    FileContent = attachment.FileContent,
                    SizeBytes = attachment.SizeBytes,
                    Checksum = attachment.Checksum,
                    UploadedByUserId = userId,
                    UploadedAtUtc = now
                });
            }

            // 12. Insert the new revision.

            _dbContext.CaseRevisions.Add(newRevision);

            await _dbContext.SaveChangesAsync();

            // 13. Copy only retained files inside SQL Server.
            // IDs were validated against the current base revision above.
            foreach (var retainedAttachment in retained)
            {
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
            WHERE RevisionId = {currentRevision.RevisionId}
              AND AttachmentId = {retainedAttachment.AttachmentId};
            ");
            }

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
                    $"Published version: {nextVersionNumber}; " +
                    $"Attachments: {attachmentCount} (retained: {retained.Count}, new: {attachments.Count})."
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

                AttachmentCount = attachmentCount,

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

        // Handle SQL Server concurrency deadlocks.

        catch (Exception ex)
            when (HasSqlError(ex, 1205))
        {
            // SQL Server has already rolled back
            // the deadlock victim's transaction.

            return Conflict(new
            {
                Code = "CONCURRENT_OPERATION_CONFLICT",
                Message = "A concurrent operation interrupted the update. Reload the case and try again."
            });
        }

        // Handle duplicate database records and unique constraints.

        catch (Exception ex)
            when (HasSqlError(ex, 2601, 2627))
        {
            await transaction.RollbackAsync();

            return Conflict(new
            {
                Code = "DATABASE_RECORD_CONFLICT",
                Message = "The update conflicts with an existing database record. Reload the case and try again."
            });
        }
    }


    // =====================================================
    // GET /api/cases/{id}/revisions
    // =====================================================

    /// <summary>
    /// Returns the published revision history of a case.
    /// Unpublished proposals are excluded.
    /// Revision authorship is visible only to managers.
    /// </summary>
    [HttpGet("{id:int}/revisions")]
    public async Task<IActionResult> GetRevisionHistory(int id)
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


        // 3. Retrieve the case and its published revisions.

        var result = await _dbContext.Cases
            .AsNoTracking()

            .Where(c =>
                c.CaseId == id &&
                c.CurrentPublishedRevisionId != null &&
                c.CurrentPublishedRevision!
                    .PublishedVersionNumber != null &&
                c.CurrentPublishedRevision!
                    .PublishedAtUtc != null)

            .Select(c => new CaseRevisionHistoryDto
            {
                CaseId = c.CaseId,

                CurrentTitle =
                    c.CurrentPublishedRevision!.Title,

                CurrentRevisionId =
                    c.CurrentPublishedRevisionId!.Value,

                CurrentVersionNumber =
                    c.CurrentPublishedRevision!
                        .PublishedVersionNumber!.Value,

                IsOwner = c.AuthorUserId == userId,

                TotalRevisions = c.Revisions.Count(r =>
                    r.PublishedVersionNumber != null &&
                    r.PublishedAtUtc != null),

                Revisions = c.Revisions

                    // Exclude unpublished proposals.

                    .Where(r =>
                        r.PublishedVersionNumber != null &&
                        r.PublishedAtUtc != null)

                    // Latest published version first.

                    .OrderByDescending(r =>
                        r.PublishedVersionNumber)

                    .Select(r => new CaseRevisionListItemDto
                    {
                        RevisionId = r.RevisionId,

                        VersionNumber =
                            r.PublishedVersionNumber!.Value,

                        Title = r.Title,

                        ModuleId = r.ModuleId,

                        ModuleName = r.Module.Name,

                        PublishedAtUtc =
                            r.PublishedAtUtc!.Value,

                        IsCurrent =
                            r.RevisionId ==
                            c.CurrentPublishedRevisionId,

                        AttachmentCount =
                            r.Attachments.Count(),

                        // Manager-only information.

                        SubmittedByUserId =
                            isManager
                                ? r.SubmittedByUserId
                                : null,

                        SubmittedByName =
                            isManager
                                ? r.SubmittedBy.FullName
                                : null,

                        SubmittedByEmail =
                            isManager
                                ? r.SubmittedBy.Email
                                : null
                    })

                    .ToList()
            })

            .AsSingleQuery()
            .FirstOrDefaultAsync();


        // 4. Handle missing or unpublished cases.

        if (result == null)
        {
            return NotFound(new
            {
                Message = "Published case not found."
            });
        }


        // 5. Return published revision history.

        return Ok(result);
    }


    // =====================================================
    // GET /api/cases/{id}/revisions/{revisionId}
    // =====================================================

    /// <summary>
    /// Returns the complete documentation of a specific
    /// published revision belonging to a case.
    /// </summary>
    [HttpGet("{id:int}/revisions/{revisionId:int}")]
    public async Task<IActionResult> GetRevisionDetails(
        int id,
        int revisionId)
    {
        // 1. Validate both identifiers.

        if (id <= 0 || revisionId <= 0)
        {
            return BadRequest(new
            {
                Message = "Invalid case ID or revision ID."
            });
        }


        // 2. Identify the authenticated user.

        var userId = _userManager.GetUserId(User);

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var isManager = User.IsInRole("Manager");


        // 3. Retrieve the requested published revision.

        var result = await _dbContext.CaseRevisions
            .AsNoTracking()

            .Where(r =>
                r.RevisionId == revisionId &&
                r.CaseId == id &&
                r.PublishedVersionNumber != null &&
                r.PublishedAtUtc != null &&
                r.Case.CurrentPublishedRevisionId != null &&
                r.Case.CurrentPublishedRevision!
                    .PublishedVersionNumber != null &&
                r.Case.CurrentPublishedRevision!
                    .PublishedAtUtc != null)

            .Select(r => new CaseRevisionDetailsDto
            {
                // Case and revision information

                CaseId = r.CaseId,

                RevisionId = r.RevisionId,

                VersionNumber =
                    r.PublishedVersionNumber!.Value,

                CreatedAtUtc =
                    r.Case.CreatedAtUtc,

                SubmittedAtUtc =
                    r.SubmittedAtUtc,

                PublishedAtUtc =
                    r.PublishedAtUtc!.Value,

                IsOwner =
                    r.Case.AuthorUserId == userId,

                IsCurrent =
                    r.RevisionId ==
                    r.Case.CurrentPublishedRevisionId,


                // Module information

                ModuleId = r.ModuleId,

                ModuleName = r.Module.Name,

                ModuleArabicName = r.Module.ArabicName,


                // Complete historical documentation

                Title = r.Title,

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


                // Historical revision keywords

                Keywords = r.Keywords
                    .OrderBy(k => k.NormalizedKeyword)
                    .Select(k =>
                        k.DisplayKeyword ??
                        k.NormalizedKeyword)
                    .ToList(),


                // Related published cases

                RelatedCases = r.RelatedCases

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


                // Historical attachment metadata only

                Attachments = r.Attachments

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
                    isManager
                        ? r.Case.AuthorUserId
                        : null,

                AuthorName =
                    isManager
                        ? r.Case.Author.FullName
                        : null,

                AuthorEmail =
                    isManager
                        ? r.Case.Author.Email
                        : null,


                // Historical revision submitter
                // Managers only

                SubmittedByUserId =
                    isManager
                        ? r.SubmittedByUserId
                        : null,

                SubmittedByName =
                    isManager
                        ? r.SubmittedBy.FullName
                        : null,

                SubmittedByEmail =
                    isManager
                        ? r.SubmittedBy.Email
                        : null
            })

            .AsSplitQuery()
            .FirstOrDefaultAsync();


        // 4. Handle missing, mismatched or
        // unpublished revisions.

        if (result == null)
        {
            return NotFound(new
            {
                Message = "Published revision not found."
            });
        }


        // 5. Return historical documentation.

        return Ok(result);
    }


    // =====================================================
    // POST /api/cases/{id}/edit-requests
    // =====================================================

    /// <summary>
    /// Allows an employee to propose changes to another
    /// user's published case without publishing the changes.
    /// </summary>
    [HttpPost("{id:int}/edit-requests")]
    [Authorize(Roles = "Employee")]
    [Consumes("application/json")]
    public Task<IActionResult> CreateEditRequest(
        int id,
        [FromBody] CreateEditRequestDto request)
    {
        return CreateEditRequestInternalAsync(
            id, request, Array.Empty<ValidatedAttachment>());
    }

    [HttpPost("{id:int}/edit-requests")]
    [Authorize(Roles = "Employee")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(AttachmentRules.MaxRequestSizeBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = AttachmentRules.MaxRequestSizeBytes)]
    public async Task<IActionResult> CreateEditRequestWithAttachments(
        int id,
        [FromForm] MultipartCaseRequestDto request,
        CancellationToken cancellationToken)
    {
        if (User.IsInRole("Manager"))
            return StatusCode(StatusCodes.Status403Forbidden,
                new { Message = "Managers must use direct editing when permitted." });

        if (id <= 0)
            return BadRequest(new { Message = "Invalid case ID." });

        CreateEditRequestDto? documentation;
        try
        {
            documentation = JsonSerializer.Deserialize<CreateEditRequestDto>(
                request.Documentation,
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
        }
        catch (JsonException)
        {
            return BadRequest(new { Message = "Invalid documentation JSON." });
        }

        if (documentation == null)
            return BadRequest(new { Message = "Documentation is required." });

        if (!TryValidateModel(documentation, nameof(request.Documentation)))
            return ValidationProblem(ModelState);

        List<ValidatedAttachment> attachments;
        try
        {
            attachments = await _attachmentValidationService.ValidateAsync(
                request.Files, cancellationToken);
        }
        catch (AttachmentValidationException exception)
        {
            return BadRequest(new { Code = "INVALID_ATTACHMENT", Message = exception.Message });
        }

        return await CreateEditRequestInternalAsync(id, documentation, attachments);
    }

    private async Task<IActionResult> CreateEditRequestInternalAsync(
        int id,
        CreateEditRequestDto request,
        IReadOnlyCollection<ValidatedAttachment> attachments)
    {
        // 1. Validate the case ID.

        if (id <= 0)
        {
            return BadRequest(new
            {
                Message = "Invalid case ID."
            });
        }


        // 2. Identify the authenticated employee.

        var userId = _userManager.GetUserId(User);

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        // Managers use direct editing instead.

        if (User.IsInRole("Manager"))
        {
            return StatusCode(
                StatusCodes.Status403Forbidden,
                new
                {
                    Message =
                        "Managers must use direct editing when permitted."
                });
        }


        // 3. Start the database transaction.

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                IsolationLevel.Serializable);

        try
        {
            // 4. Retrieve the current published case.

            var existingCase = await _dbContext.Cases
                .AsNoTracking()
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


            // 5. Employees must directly edit their own cases.

            if (existingCase.AuthorUserId == userId)
            {
                return StatusCode(
                    StatusCodes.Status403Forbidden,
                    new
                    {
                        Message =
                            "You own this case. Use direct editing instead."
                    });
            }

            var currentRevision =
                existingCase.CurrentPublishedRevision!;


            // 6. Validate the base revision.

            if (request.BaseRevisionId !=
                currentRevision.RevisionId)
            {
                return Conflict(new
                {
                    Message =
                        "The case has been updated. Reload the latest revision before submitting your proposal.",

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
                    Message =
                        "The selected module does not exist or is inactive."
                });
            }


            // 8. Validate related cases.

            var relatedCaseIds =
                request.RelatedCaseIds ?? new List<int>();

            if (relatedCaseIds.Contains(id))
            {
                return BadRequest(new
                {
                    Message =
                        "A case cannot reference itself as a related case."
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
                        Message =
                            "One or more related cases do not exist or are not published."
                    });
                }
            }


            // 9. Prevent multiple pending edit requests
            // for the same case.

            var existingPendingRequest =
                await _dbContext.CaseEditRequests
                    .AnyAsync(e =>
                        e.CaseId == id &&
                        e.Status == CaseEditRequestStatus.Pending);

            if (existingPendingRequest)
            {
                return Conflict(new
                {
                    Code = "CASE_EDIT_REQUEST_PENDING",

                    Message =
                        "An edit request has already been submitted " +
                        "for this case and is awaiting manager review. " +
                        "You can submit a new request once the " +
                        "existing request has been reviewed."
                });
            }

            // Validate the final attachment selection against the current base revision.
            var selectedIds = request.RetainedAttachmentIds;
            if (selectedIds != null &&
                (selectedIds.Count > AttachmentRules.MaxAttachmentsPerRevision ||
                 selectedIds.Any(x => x <= 0) ||
                 selectedIds.Distinct().Count() != selectedIds.Count))
            {
                return BadRequest(new
                {
                    Code = "INVALID_ATTACHMENT_SELECTION",
                    Message = "Retained attachment IDs must be unique, positive and within the attachment limit."
                });
            }

            var retainedQuery = _dbContext.Attachments.AsNoTracking()
                .Where(x => x.RevisionId == currentRevision.RevisionId);

            if (selectedIds != null)
            {
                retainedQuery = selectedIds.Count == 0
                    ? retainedQuery.Where(x => false)
                    : retainedQuery.Where(x => selectedIds.Contains(x.AttachmentId));
            }

            var retained = await retainedQuery
                .Select(x => new { x.AttachmentId, x.SizeBytes })
                .Take(AttachmentRules.MaxAttachmentsPerRevision + 1)
                .ToListAsync();

            if (selectedIds != null && retained.Count != selectedIds.Count)
            {
                return BadRequest(new
                {
                    Code = "INVALID_ATTACHMENT_SELECTION",
                    Message = "Every retained attachment must belong to the current base revision."
                });
            }

            var attachmentCount = retained.Count + attachments.Count;
            if (attachmentCount > AttachmentRules.MaxAttachmentsPerRevision ||
                retained.Any(x => x.SizeBytes <= 0 || x.SizeBytes > AttachmentRules.MaxFileSizeBytes) ||
                retained.Sum(x => x.SizeBytes) + attachments.Sum(x => x.SizeBytes) > AttachmentRules.MaxTotalSizeBytes)
            {
                return BadRequest(new
                {
                    Code = "INVALID_ATTACHMENT",
                    Message = "The final revision exceeds the permitted attachment count or size limits."
                });
            }

            var now = DateTime.UtcNow;
            // 10. Create the unpublished proposed revision.

            var proposedRevision = new CaseRevision
            {
                CaseId = existingCase.CaseId,

                SubmittedByUserId = userId,

                SubmittedAtUtc = now,

                // Do not publish the proposal.

                PublishedVersionNumber = null,

                PublishedAtUtc = null,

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


            // 11. Add the proposed keywords.

            foreach (var keyword in request.Keywords)
            {
                var displayKeyword = keyword.Trim();

                proposedRevision.Keywords.Add(
                    new CaseRevisionKeyword
                    {
                        DisplayKeyword = displayKeyword,

                        NormalizedKeyword =
                            displayKeyword.ToUpperInvariant()
                    });
            }


            // 12. Add proposed related cases.

            foreach (var relatedCaseId in relatedCaseIds)
            {
                proposedRevision.RelatedCases.Add(
                    new CaseRevisionRelatedCase
                    {
                        RelatedCaseId = relatedCaseId
                    });
            }


            // Add newly uploaded files to the proposed revision only.
            foreach (var attachment in attachments)
            {
                proposedRevision.Attachments.Add(new Attachment
                {
                    DisplayFileName = attachment.DisplayFileName,
                    ContentType = attachment.ContentType,
                    FileContent = attachment.FileContent,
                    SizeBytes = attachment.SizeBytes,
                    Checksum = attachment.Checksum,
                    UploadedByUserId = userId,
                    UploadedAtUtc = now
                });
            }

            // 13. Insert the proposed revision.

            _dbContext.CaseRevisions.Add(proposedRevision);

            await _dbContext.SaveChangesAsync();


            // 14. Copy only retained files inside SQL Server.
            // IDs were validated against the current base revision above.
            foreach (var retainedAttachment in retained)
            {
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
                {proposedRevision.RevisionId},
                FileContent,
                DisplayFileName,
                ContentType,
                SizeBytes,
                UploadedByUserId,
                UploadedAtUtc,
                Checksum
            FROM Attachments
            WHERE RevisionId = {currentRevision.RevisionId}
              AND AttachmentId = {retainedAttachment.AttachmentId};
            ");
            }

            // 15. Create the pending edit request.

            var editRequest = new CaseEditRequest
            {
                CaseId = existingCase.CaseId,

                RequestedByUserId = userId,

                BaseRevisionId =
                    currentRevision.RevisionId,

                ProposedRevisionId =
                    proposedRevision.RevisionId,

                Status =
                    CaseEditRequestStatus.Pending,

                SubmittedAtUtc = now,

                ReviewedByUserId = null,

                ReviewedAtUtc = null,

                DecisionNote = null
            };

            _dbContext.CaseEditRequests.Add(editRequest);

            await _dbContext.SaveChangesAsync();


            // 16. Record the submission in AuditLogs.

            _dbContext.AuditLogs.Add(new AuditLog
            {
                ActorUserId = userId,

                Action = "EditRequestSubmitted",

                TargetType = "CaseEditRequest",

                TargetId =
                    editRequest.EditRequestId.ToString(),

                Outcome = "Success",

                OccurredAtUtc = now,

                Metadata =
                    $"Case: {existingCase.CaseId}; " +
                    $"Base revision: {currentRevision.RevisionId}; " +
                    $"Proposed revision: {proposedRevision.RevisionId}; " +
                    $"Attachments: {attachmentCount} (retained: {retained.Count}, new: {attachments.Count})."
            });

            await _dbContext.SaveChangesAsync();


            // 17. Commit the transaction.
            // The current published revision is unchanged.

            await transaction.CommitAsync();


            // 18. Return the created edit request.

            return CreatedAtAction(
                nameof(EditRequestsController.GetMyEditRequestDetails),
                "EditRequests",
                new { id = editRequest.EditRequestId },
                new CreateEditRequestResponseDto
                {
                    EditRequestId =
                        editRequest.EditRequestId,

                    CaseId =
                        editRequest.CaseId,

                    BaseRevisionId =
                        editRequest.BaseRevisionId,

                    ProposedRevisionId =
                        editRequest.ProposedRevisionId,

                    Title =
                        proposedRevision.Title,

                    Status =
                        editRequest.Status.ToString(),

                    SubmittedAtUtc =
                        editRequest.SubmittedAtUtc,

                    Message =
                        "Edit request submitted successfully for manager review."
                });
        }

        // Handle SQL Server concurrency deadlocks.

        catch (Exception ex)
            when (HasSqlError(ex, 1205))
        {
            // SQL Server has already rolled back
            // the deadlock victim's transaction.

            return Conflict(new
            {
                Code = "CONCURRENT_OPERATION_CONFLICT",

                Message =
                    "A concurrent operation interrupted the submission. " +
                    "Reload the case and try again."
            });
        }

        // Handle unique index and constraint violations.

        catch (Exception ex)
            when (HasSqlError(ex, 2601, 2627))
        {
            await transaction.RollbackAsync();

            return Conflict(new
            {
                Code = "DATABASE_RECORD_CONFLICT",

                Message =
                    "The submission conflicts with an existing database record."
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


    private static bool HasSqlError(
        Exception exception,
        params int[] errorNumbers)
    {
        Exception? currentException = exception;

        while (currentException != null)
        {
            if (currentException is SqlException sqlException)
            {
                foreach (SqlError error in sqlException.Errors)
                {
                    if (errorNumbers.Contains(error.Number))
                    {
                        return true;
                    }
                }
            }

            currentException = currentException.InnerException;
        }

        return false;
    }

}
