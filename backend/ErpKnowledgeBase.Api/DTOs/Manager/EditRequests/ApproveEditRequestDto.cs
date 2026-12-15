
using System.ComponentModel.DataAnnotations;

namespace ErpKnowledgeBase.Api.DTOs.Manager.EditRequests;

/// <summary>
/// Represents a manager's approval decision.
/// Feedback is optional when approving.
/// </summary>
public class ApproveEditRequestDto
{
    [StringLength(
        2000,
        ErrorMessage =
            "Decision note cannot exceed 2000 characters.")]
    public string? DecisionNote { get; set; }
}
