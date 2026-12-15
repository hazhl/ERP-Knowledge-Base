
namespace ErpKnowledgeBase.Api.DTOs.EditRequests;

/// <summary>
/// Returned after an employee successfully
/// submits an edit request for manager review.
/// </summary>
public class CreateEditRequestResponseDto
{
    public int EditRequestId { get; set; }

    public int CaseId { get; set; }

    public int BaseRevisionId { get; set; }

    public int ProposedRevisionId { get; set; }

    public string Title { get; set; }
        = string.Empty;

    public string Status { get; set; }
        = string.Empty;

    public DateTime SubmittedAtUtc { get; set; }

    public string Message { get; set; }
        = string.Empty;
}
