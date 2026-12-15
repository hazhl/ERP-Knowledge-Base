
namespace ErpKnowledgeBase.Api.DTOs.Notifications;

/// <summary>
/// Represents a notification belonging to
/// the authenticated recipient.
/// </summary>
public class NotificationDto
{
    // Notification information

    public int NotificationId { get; set; }

    public string Type { get; set; }
        = string.Empty;


    // Display information

    public string Title { get; set; }
        = string.Empty;

    public string Message { get; set; }
        = string.Empty;

    public string? CaseTitle { get; set; }

    public string? DecisionNote { get; set; }


    // Navigation references

    public int? CaseId { get; set; }

    public int? EditRequestId { get; set; }

    public int? RevisionId { get; set; }

    public int? PublishedVersionNumber { get; set; }


    // Notification status

    public DateTime CreatedAtUtc { get; set; }

    public DateTime? ReadAtUtc { get; set; }

    public bool IsRead => ReadAtUtc.HasValue;
}
