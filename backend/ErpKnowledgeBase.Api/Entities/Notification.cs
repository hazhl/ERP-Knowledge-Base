
namespace ErpKnowledgeBase.Api.Entities;

public class Notification
{
    public int NotificationId { get; set; }

    // Employee receiving notification
    public string RecipientUserId { get; set; } = string.Empty;
    public User Recipient { get; set; } = null!;

    // Related edit request
    public int EditRequestId { get; set; }
    public CaseEditRequest EditRequest { get; set; } = null!;

    public DateTime CreatedAtUtc { get; set; }
        = DateTime.UtcNow;

    public DateTime? ReadAtUtc { get; set; }
}
