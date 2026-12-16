
namespace ErpKnowledgeBase.Api.DTOs.Manager.AuditLogs;

/// <summary>
/// Represents a paginated collection of
/// manager-accessible audit events.
/// </summary>
public class PaginatedAuditLogsResponseDto
{
    public List<AuditLogListItemDto> Items { get; set; }
        = new();


    // Pagination information

    public int Page { get; set; }

    public int PageSize { get; set; }

    public int TotalCount { get; set; }

    public int TotalPages { get; set; }

    public bool HasPreviousPage { get; set; }

    public bool HasNextPage { get; set; }


    // Applied search and filters

    public string? Search { get; set; }

    public string? ActorUserId { get; set; }

    public string? Action { get; set; }

    public string? TargetType { get; set; }

    public string? TargetId { get; set; }

    public string? Outcome { get; set; }

    public DateTimeOffset? FromUtc { get; set; }

    public DateTimeOffset? ToUtc { get; set; }

    public string SortBy { get; set; } = "newest";
}
