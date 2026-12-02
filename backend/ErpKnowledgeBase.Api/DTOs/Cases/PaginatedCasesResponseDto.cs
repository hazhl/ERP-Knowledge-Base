
namespace ErpKnowledgeBase.Api.DTOs.Cases;

/// <summary>
/// Represents a paginated collection of published cases.
/// </summary>
public class PaginatedCasesResponseDto
{
    public List<CaseListItemDto> Items { get; set; } = new();

    public int Page { get; set; }

    public int PageSize { get; set; }

    public int TotalCount { get; set; }

    public int TotalPages { get; set; }

    public bool HasPreviousPage { get; set; }

    public bool HasNextPage { get; set; }
}
