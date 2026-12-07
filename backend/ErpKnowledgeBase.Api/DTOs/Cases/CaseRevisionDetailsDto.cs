
namespace ErpKnowledgeBase.Api.DTOs.Cases;

/// <summary>
/// Represents the complete documentation of
/// a specific published case revision.
/// </summary>
public class CaseRevisionDetailsDto : CaseDetailsDto
{
    public bool IsCurrent { get; set; }

    public DateTime SubmittedAtUtc { get; set; }
}
