
namespace ErpKnowledgeBase.Api.DTOs.EditRequests;

/// <summary>
/// Represents a summary of an employee's
/// submitted edit request.
/// </summary>
public class EditRequestListItemDto
{
    public int EditRequestId { get; set; }

    public int CaseId { get; set; }

    public string CurrentCaseTitle { get; set; }
        = string.Empty;

    public string ProposedTitle { get; set; }
        = string.Empty;

    public int BaseRevisionId { get; set; }

    public int BaseVersionNumber { get; set; }

    public int ProposedRevisionId { get; set; }

    public int? CurrentRevisionId { get; set; }

    public int? CurrentVersionNumber { get; set; }

    public string Status { get; set; }
        = string.Empty;

    public bool IsOutdated { get; set; }

    public DateTime SubmittedAtUtc { get; set; }

    public DateTime? ReviewedAtUtc { get; set; }

    public string? DecisionNote { get; set; }
}
