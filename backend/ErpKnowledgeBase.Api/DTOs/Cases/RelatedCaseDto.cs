
namespace ErpKnowledgeBase.Api.DTOs.Cases;

/// <summary>
/// Represents a reference to another published case.
/// </summary>
public class RelatedCaseDto
{
    public int CaseId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string ModuleName { get; set; } = string.Empty;
}
