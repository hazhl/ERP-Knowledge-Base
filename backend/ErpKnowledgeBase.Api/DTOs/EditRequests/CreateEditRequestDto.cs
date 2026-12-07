
using ErpKnowledgeBase.Api.DTOs.Cases;

namespace ErpKnowledgeBase.Api.DTOs.EditRequests;

/// <summary>
/// Represents an employee's proposed changes
/// to another user's published case.
///
/// Submitting this request does not publish
/// the proposed documentation.
/// </summary>
public class CreateEditRequestDto : UpdateCaseRequestDto
{
}
