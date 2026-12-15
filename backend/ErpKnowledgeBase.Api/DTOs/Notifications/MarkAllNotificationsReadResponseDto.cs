
namespace ErpKnowledgeBase.Api.DTOs.Notifications;

/// <summary>
/// Represents the result of marking all
/// unread personal notifications as read.
/// </summary>
public class MarkAllNotificationsReadResponseDto
{
    public int UpdatedCount { get; set; }

    public int UnreadCount { get; set; }
}
