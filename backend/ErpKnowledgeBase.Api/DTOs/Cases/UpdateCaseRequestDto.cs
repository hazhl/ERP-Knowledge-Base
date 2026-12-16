
using System.ComponentModel.DataAnnotations;

namespace ErpKnowledgeBase.Api.DTOs.Cases;

/// <summary>
/// Represents a request to update an existing case
/// and publish a new revision.
/// </summary>
public class UpdateCaseRequestDto : CreateCaseRequestDto
{
    /// <summary>
    /// The published revision that the employee
    /// originally opened for editing.
    /// Used to detect outdated edits.
    /// </summary>
    [Range(1, int.MaxValue)]
    public int BaseRevisionId { get; set; }
    public List<int>? RetainedAttachmentIds { get; set; }

}
