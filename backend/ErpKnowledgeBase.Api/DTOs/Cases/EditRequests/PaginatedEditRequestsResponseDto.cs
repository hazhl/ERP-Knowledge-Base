
namespace ErpKnowledgeBase.Api.DTOs.EditRequests;

/// <summary>
/// Represents a paginated collection of
/// submitted edit requests.
/// </summary>
public class PaginatedEditRequestsResponseDto
{
    public List<EditRequestListItemDto> Items { get; set; }
        = new();

    public int Page { get; set; }

    public int PageSize { get; set; }

    public int TotalCount { get; set; }

    public int TotalPages { get; set; }

    public bool HasPreviousPage { get; set; }

    public bool HasNextPage { get; set; }
}
