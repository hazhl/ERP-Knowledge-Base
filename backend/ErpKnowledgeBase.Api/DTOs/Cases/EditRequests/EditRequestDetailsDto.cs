
namespace ErpKnowledgeBase.Api.DTOs.EditRequests;

/// <summary>
/// Represents a submitted edit request with its
/// original and proposed documentation snapshots.
/// </summary>
public class EditRequestDetailsDto : EditRequestListItemDto
{
    public RevisionSnapshotDto BaseRevision { get; set; }
        = new();

    public RevisionSnapshotDto ProposedRevision { get; set; }
        = new();
}
