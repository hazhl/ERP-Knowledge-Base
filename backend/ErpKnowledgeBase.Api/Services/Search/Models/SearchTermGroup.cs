
namespace ErpKnowledgeBase.Api.Services.Search.Models;

/// <summary>
/// Represents one search expression and
/// its equivalent bilingual terms.
/// </summary>
public class SearchTermGroup
{
    public string OriginalTerm { get; set; }
        = string.Empty;

    public List<int> ConceptIds { get; set; }
        = new();

    public List<ExpandedSearchTerm> Terms { get; set; }
        = new();
}
