
namespace ErpKnowledgeBase.Api.DTOs.Manager.EditRequests;

/// <summary>
/// Represents the result of a manager's
/// edit request approval or rejection.
/// </summary>
public class EditRequestDecisionResponseDto
{
    // Edit request information

    public int EditRequestId { get; set; }

    public int CaseId { get; set; }

    public string Status { get; set; }
        = string.Empty;


    // Revision information

    public int BaseRevisionId { get; set; }

    public int ProposedRevisionId { get; set; }

    public int CurrentRevisionId { get; set; }

    public int CurrentVersionNumber { get; set; }


    // Populated only when the proposal is approved

    public int? PublishedRevisionId { get; set; }

    public int? PublishedVersionNumber { get; set; }

    public DateTime? PublishedAtUtc { get; set; }


    // Decision information

    public DateTime ReviewedAtUtc { get; set; }

    public string? DecisionNote { get; set; }


    // Notification created for the requester

    public int NotificationId { get; set; }


    // Operation result

    public string Message { get; set; }
        = string.Empty;
}
