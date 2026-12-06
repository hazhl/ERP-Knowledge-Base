
using ErpKnowledgeBase.Api.Enums;

namespace ErpKnowledgeBase.Api.Entities;

public class Notification
{
    public int NotificationId { get; set; }

    // Employee receiving the notification

    public string RecipientUserId { get; set; }
        = string.Empty;

    public User Recipient { get; set; } = null!;


    // Notification category

    public NotificationType Type { get; set; }


    // Related edit request, when applicable

    public int? EditRequestId { get; set; }

    public CaseEditRequest? EditRequest { get; set; }


    // Related published revision, when applicable

    public int? RevisionId { get; set; }

    public CaseRevision? Revision { get; set; }


    // Notification timestamps

    public DateTime CreatedAtUtc { get; set; }
        = DateTime.UtcNow;

    public DateTime? ReadAtUtc { get; set; }
}
