
using System.ComponentModel.DataAnnotations;

namespace ErpKnowledgeBase.Api.DTOs.Manager.EditRequests;

/// <summary>
/// Represents a manager's rejection decision.
/// Nonblank explanatory feedback is mandatory.
/// </summary>
public class RejectEditRequestDto
{
    [Required(
        ErrorMessage =
            "A decision note is required when rejecting an edit request.")]

    [StringLength(
        2000,
        ErrorMessage =
            "Decision note cannot exceed 2000 characters.")]

    public string DecisionNote { get; set; }
        = string.Empty;
}
