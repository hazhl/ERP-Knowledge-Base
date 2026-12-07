
using System.Text.Json.Serialization;

namespace ErpKnowledgeBase.Api.DTOs.Cases;

/// <summary>
/// Represents one published revision
/// in a case's revision history.
/// </summary>
public class CaseRevisionListItemDto
{
    public int RevisionId { get; set; }

    public int VersionNumber { get; set; }

    public string Title { get; set; } = string.Empty;

    public int ModuleId { get; set; }

    public string ModuleName { get; set; } = string.Empty;

    public DateTime PublishedAtUtc { get; set; }

    public bool IsCurrent { get; set; }

    public int AttachmentCount { get; set; }


    // Manager-only revision authorship information

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SubmittedByUserId { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SubmittedByName { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SubmittedByEmail { get; set; }
}
