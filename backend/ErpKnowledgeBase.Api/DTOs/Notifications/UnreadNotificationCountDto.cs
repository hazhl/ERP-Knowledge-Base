
namespace ErpKnowledgeBase.Api.DTOs.Notifications;

/// <summary>
/// Represents the total number of unread
/// notifications for the authenticated user.
/// </summary>
public class UnreadNotificationCountDto
{
    public int UnreadCount { get; set; }
}
