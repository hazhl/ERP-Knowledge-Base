
namespace ErpKnowledgeBase.Api.Services.Search.Models;

/// <summary>
/// Represents the complete normalized and
/// expanded user search query.
/// </summary>
public class ExpandedSearchQuery
{
    public string OriginalQuery { get; set; }
        = string.Empty;

    public string NormalizedQuery { get; set; }
        = string.Empty;

    public List<SearchTermGroup> Groups { get; set; }
        = new();

    public bool HasSearchTerms => Groups.Count > 0;
}
