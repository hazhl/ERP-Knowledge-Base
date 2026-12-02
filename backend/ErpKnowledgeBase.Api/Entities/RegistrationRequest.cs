using ErpKnowledgeBase.Api.Enums;

namespace ErpKnowledgeBase.Api.Entities;

public class RegistrationRequest
{
    public int RegistrationRequestId { get; set; }

    // Employee requesting access
    public string RequesterUserId { get; set; } = string.Empty;
    public User Requester { get; set; } = null!;

    // Request status
    public RegistrationRequestStatus Status { get; set; }
        = RegistrationRequestStatus.Pending;

    public DateTime SubmittedAtUtc { get; set; }
        = DateTime.UtcNow;

    // Manager reviewing the request
    public string? ReviewedByUserId { get; set; }
    public User? ReviewedBy { get; set; }

    public DateTime? ReviewedAtUtc { get; set; }

    // Manager's approval/rejection notes
    public string? DecisionNote { get; set; }
}