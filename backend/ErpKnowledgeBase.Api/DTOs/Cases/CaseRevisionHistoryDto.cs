
namespace ErpKnowledgeBase.Api.DTOs.Cases;

/// <summary>
/// Represents the published revision history
/// of a specific case.
/// </summary>
public class CaseRevisionHistoryDto
{
    public int CaseId { get; set; }

    public string CurrentTitle { get; set; }
        = string.Empty;

    public int CurrentRevisionId { get; set; }

    public int CurrentVersionNumber { get; set; }

    public bool IsOwner { get; set; }

    public int TotalRevisions { get; set; }

    public List<CaseRevisionListItemDto> Revisions
    { get; set; } = new();
}
