
using ErpKnowledgeBase.Api.Data;
using ErpKnowledgeBase.Api.DTOs.Manager.AuditLogs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ErpKnowledgeBase.Api.Controllers;

[ApiController]
[Route("api/manager/audit-logs")]
[Authorize(Policy = "ManagerOnly")]
public class ManagerAuditLogsController : ControllerBase
{
    private readonly ApplicationDbContext _dbContext;


    public ManagerAuditLogsController(
        ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }


    // =====================================================
    // GET /api/manager/audit-logs
    // =====================================================

    /// <summary>
    /// Returns a searchable, filterable and paginated
    /// collection of audit events for authorized managers.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetAuditLogs(
        [FromQuery] AuditLogQueryDto request,
        CancellationToken cancellationToken)
    {
        // 1. Prevent caching of sensitive audit information.

        Response.Headers["Cache-Control"] =
            "private, no-store";


        // 2. Normalize search and filter parameters.

        var search = NormalizeOptionalText(
            request.Search);

        var actorUserId = NormalizeOptionalText(
            request.ActorUserId);

        var action = NormalizeOptionalText(
            request.Action);

        var targetType = NormalizeOptionalText(
            request.TargetType);

        var targetId = NormalizeOptionalText(
            request.TargetId);

        var outcome = NormalizeOptionalText(
            request.Outcome);

        var sortBy =
            request.SortBy.Trim().ToLowerInvariant();


        // 3. Calculate the pagination offset.

        var offset =
            ((long)request.Page - 1) * request.PageSize;

        if (offset < 0 || offset > int.MaxValue)
        {
            return BadRequest(new
            {
                Message = "The requested page is too large."
            });
        }


        // 4. Initialize the read-only audit query.

        var query = _dbContext.AuditLogs
            .AsNoTracking()
            .AsQueryable();


        // =================================================
        // 5. Apply general text search.
        // =================================================

        if (search != null)
        {
            query = query.Where(a =>

                a.Action.Contains(search) ||

                a.TargetType.Contains(search) ||

                a.TargetId.Contains(search) ||

                (
                    a.Actor != null &&

                    (
                        a.Actor.FullName.Contains(search) ||

                        (
                            a.Actor.Email != null &&

                            a.Actor.Email.Contains(search)
                        )
                    )
                )
            );
        }


        // =================================================
        // 6. Apply specific filters.
        // =================================================

        if (actorUserId != null)
        {
            query = query.Where(a =>
                a.ActorUserId == actorUserId);
        }


        if (action != null)
        {
            query = query.Where(a =>
                a.Action == action);
        }


        if (targetType != null)
        {
            query = query.Where(a =>
                a.TargetType == targetType);
        }


        if (targetId != null)
        {
            query = query.Where(a =>
                a.TargetId == targetId);
        }


        if (outcome != null)
        {
            query = query.Where(a =>
                a.Outcome == outcome);
        }


        // =================================================
        // 7. Apply UTC date range filters.
        // =================================================

        if (request.FromUtc.HasValue)
        {
            var fromUtc =
                request.FromUtc.Value.UtcDateTime;

            query = query.Where(a =>
                a.OccurredAtUtc >= fromUtc);
        }


        if (request.ToUtc.HasValue)
        {
            var toUtc =
                request.ToUtc.Value.UtcDateTime;

            query = query.Where(a =>
                a.OccurredAtUtc < toUtc);
        }


        // =================================================
        // 8. Count matching audit records.
        // =================================================

        var totalCount = await query.CountAsync(
            cancellationToken);


        // =================================================
        // 9. Apply deterministic chronological sorting.
        // =================================================

        var orderedQuery = sortBy == "oldest"

            ? query
                .OrderBy(a => a.OccurredAtUtc)
                .ThenBy(a => a.AuditLogId)

            : query
                .OrderByDescending(a => a.OccurredAtUtc)
                .ThenByDescending(a => a.AuditLogId);


        // =================================================
        // 10. Retrieve the requested page.
        // =================================================

        var items = await orderedQuery

            .Skip((int)offset)

            .Take(request.PageSize)

            .Select(a => new AuditLogListItemDto
            {
                AuditLogId = a.AuditLogId,

                ActorUserId = a.ActorUserId,

                ActorName = a.Actor != null
                    ? a.Actor.FullName
                    : null,

                ActorEmail = a.Actor != null
                    ? a.Actor.Email
                    : null,

                Action = a.Action,

                TargetType = a.TargetType,

                TargetId = a.TargetId,

                Outcome = a.Outcome,

                OccurredAtUtc = a.OccurredAtUtc
            })

            .ToListAsync(cancellationToken);


        // SQL Server datetime2 values may be materialized
        // without DateTimeKind.Utc. Preserve UTC semantics
        // when serializing the response.

        foreach (var item in items)
        {
            item.OccurredAtUtc = DateTime.SpecifyKind(
                item.OccurredAtUtc,
                DateTimeKind.Utc);
        }


        // =================================================
        // 11. Calculate pagination metadata.
        // =================================================

        var totalPages = (int)Math.Ceiling(
            totalCount / (double)request.PageSize);


        // =================================================
        // 12. Return the paginated audit response.
        // =================================================

        var response =
            new PaginatedAuditLogsResponseDto
            {
                Items = items,

                Page = request.Page,

                PageSize = request.PageSize,

                TotalCount = totalCount,

                TotalPages = totalPages,

                HasPreviousPage =
                    request.Page > 1 &&
                    totalPages > 0,

                HasNextPage =
                    request.Page < totalPages,

                Search = search,

                ActorUserId = actorUserId,

                Action = action,

                TargetType = targetType,

                TargetId = targetId,

                Outcome = outcome,

                FromUtc =
                    request.FromUtc?.ToUniversalTime(),

                ToUtc =
                    request.ToUtc?.ToUniversalTime(),

                SortBy = sortBy
            };

        return Ok(response);
    }


    // =====================================================
    // GET /api/manager/audit-logs/{id}
    // =====================================================

    /// <summary>
    /// Returns the complete details of a specific
    /// audit event, including operational metadata.
    /// </summary>
    [HttpGet("{id:long}")]
    public async Task<IActionResult> GetAuditLogDetails(
        long id,
        CancellationToken cancellationToken)
    {
        Response.Headers["Cache-Control"] =
            "private, no-store";


        // 1. Validate the audit identifier.

        if (id <= 0)
        {
            return BadRequest(new
            {
                Message = "Invalid audit log ID."
            });
        }


        // 2. Retrieve the audit event.

        var result = await _dbContext.AuditLogs

            .AsNoTracking()

            .Where(a => a.AuditLogId == id)

            .Select(a => new AuditLogDetailsDto
            {
                AuditLogId = a.AuditLogId,

                ActorUserId = a.ActorUserId,

                ActorName = a.Actor != null
                    ? a.Actor.FullName
                    : null,

                ActorEmail = a.Actor != null
                    ? a.Actor.Email
                    : null,

                Action = a.Action,

                TargetType = a.TargetType,

                TargetId = a.TargetId,

                Outcome = a.Outcome,

                OccurredAtUtc = a.OccurredAtUtc,

                Metadata = a.Metadata
            })

            .FirstOrDefaultAsync(cancellationToken);


        // 3. Handle nonexistent audit events.

        if (result == null)
        {
            return NotFound(new
            {
                Message = "Audit log not found."
            });
        }


        result.OccurredAtUtc = DateTime.SpecifyKind(
            result.OccurredAtUtc,
            DateTimeKind.Utc);


        // 4. Return the complete audit details.

        return Ok(result);
    }


    // =====================================================
    // HELPER METHODS
    // =====================================================

    private static string? NormalizeOptionalText(
        string? value)
    {
        return string.IsNullOrWhiteSpace(value)

            ? null

            : value.Trim();
    }
}
