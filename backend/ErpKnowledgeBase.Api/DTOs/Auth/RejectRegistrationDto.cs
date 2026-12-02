
using System.ComponentModel.DataAnnotations;

namespace ErpKnowledgeBase.Api.DTOs.Manager;

/// <summary>
/// Optional feedback provided when rejecting registration.
/// </summary>
public class RejectRegistrationDto
{
    [StringLength(1000)]
    public string? DecisionNote { get; set; }
}
