
using ErpKnowledgeBase.Api.DTOs.EditRequests;

namespace ErpKnowledgeBase.Api.DTOs.Manager.EditRequests;

/// <summary>
/// Represents the complete manager review details
/// of an employee's proposed edit.
/// </summary>
public class ManagerEditRequestDetailsDto
    : ManagerEditRequestListItemDto
{
    // Published revision used as the proposal's base

    public RevisionSnapshotDto BaseRevision { get; set; }
        = new();


    // Employee's proposed documentation

    public RevisionSnapshotDto ProposedRevision { get; set; }
        = new();


    // Latest published documentation

    public RevisionSnapshotDto CurrentRevision { get; set; }
        = new();


    // Identity of the base revision contributor

    public string BaseSubmittedByUserId { get; set; }
        = string.Empty;

    public string BaseSubmittedByName { get; set; }
        = string.Empty;

    public string? BaseSubmittedByEmail { get; set; }


    // Identity of the current revision contributor

    public string CurrentSubmittedByUserId { get; set; }
        = string.Empty;

    public string CurrentSubmittedByName { get; set; }
        = string.Empty;

    public string? CurrentSubmittedByEmail { get; set; }
}
