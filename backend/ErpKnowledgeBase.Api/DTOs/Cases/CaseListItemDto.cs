
using System.Text.Json.Serialization;

namespace ErpKnowledgeBase.Api.DTOs.Cases;

/// <summary>
/// Represents a published case in the knowledge base list.
/// </summary>
public class CaseListItemDto
{
    public int CaseId { get; set; }

    public int RevisionId { get; set; }

    public string Title { get; set; } = string.Empty;

    public int ModuleId { get; set; }

    public string ModuleName { get; set; } = string.Empty;

    public string? ModuleArabicName { get; set; }

    public string ProblemSummary { get; set; } = string.Empty;

    public int VersionNumber { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime PublishedAtUtc { get; set; }

    public bool IsOwner { get; set; }

    public List<string> Keywords { get; set; } = new();


    /// <summary>
    /// Calculated relevance score for a search result.
    /// Null when browsing without search terms.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? RelevanceScore { get; set; }


    // Manager-only authorship information

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AuthorUserId { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AuthorName { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AuthorEmail { get; set; }
}
