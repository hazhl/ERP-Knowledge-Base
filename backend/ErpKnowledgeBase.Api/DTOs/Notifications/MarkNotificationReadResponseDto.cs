
namespace ErpKnowledgeBase.Api.DTOs.Notifications;

/// <summary>
/// Represents the result of marking
/// an individual notification as read.
/// </summary>
public class MarkNotificationReadResponseDto
{
    public int NotificationId { get; set; }

    public DateTime ReadAtUtc { get; set; }

    public bool IsRead => true;

    public int UnreadCount { get; set; }
}
