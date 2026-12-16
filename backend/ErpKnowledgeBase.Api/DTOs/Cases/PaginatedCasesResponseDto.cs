
namespace ErpKnowledgeBase.Api.DTOs.Cases;

/// <summary>
/// Represents a paginated collection of published cases,
/// including applied search and filtering parameters.
/// </summary>
public class PaginatedCasesResponseDto
{
    public List<CaseListItemDto> Items { get; set; }
        = new();


    // Pagination information

    public int Page { get; set; }

    public int PageSize { get; set; }

    public int TotalCount { get; set; }

    public int TotalPages { get; set; }

    public bool HasPreviousPage { get; set; }

    public bool HasNextPage { get; set; }


    // Applied search parameters

    public string? Search { get; set; }

    public int? ModuleId { get; set; }

    public string? ErpVersion { get; set; }

    public string SortBy { get; set; } = "newest";

    public bool IsSearchApplied { get; set; }
}
