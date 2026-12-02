
using ErpKnowledgeBase.Api.Enums;

namespace ErpKnowledgeBase.Api.Entities;

public class CaseEditRequest
{
    public int EditRequestId { get; set; }

    // Case being edited
    public int CaseId { get; set; }
    public Case Case { get; set; } = null!;

    // Employee submitting the request
    public string RequestedByUserId { get; set; } = string.Empty;
    public User RequestedBy { get; set; } = null!;

    // Original published revision
    public int BaseRevisionId { get; set; }
    public CaseRevision BaseRevision { get; set; } = null!;

    // Proposed revision
    public int ProposedRevisionId { get; set; }
    public CaseRevision ProposedRevision { get; set; } = null!;

    public CaseEditRequestStatus Status { get; set; }
        = CaseEditRequestStatus.Pending;

    public DateTime SubmittedAtUtc { get; set; }
        = DateTime.UtcNow;

    // Manager review
    public string? ReviewedByUserId { get; set; }
    public User? ReviewedBy { get; set; }

    public DateTime? ReviewedAtUtc { get; set; }

    // Required when rejected
    public string? DecisionNote { get; set; }

    // Decision notification
    public Notification? Notification { get; set; }
}
