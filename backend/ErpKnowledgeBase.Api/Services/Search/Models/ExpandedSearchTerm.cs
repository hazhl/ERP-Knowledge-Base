
namespace ErpKnowledgeBase.Api.Services.Search.Models;

/// <summary>
/// Represents an original or expanded search term.
/// </summary>
public class ExpandedSearchTerm
{
    public string NormalizedTerm { get; set; }
        = string.Empty;

    public string? LanguageCode { get; set; }

    public bool IsOriginal { get; set; }

    public bool IsSynonym { get; set; }

    public decimal Weight { get; set; } = 1.0m;
}
