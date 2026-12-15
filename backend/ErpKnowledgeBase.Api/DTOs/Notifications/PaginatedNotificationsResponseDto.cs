
namespace ErpKnowledgeBase.Api.DTOs.Notifications;

/// <summary>
/// Represents a paginated collection of
/// the authenticated user's notifications.
/// </summary>
public class PaginatedNotificationsResponseDto
{
    public List<NotificationDto> Items { get; set; }
        = new();

    public int Page { get; set; }

    public int PageSize { get; set; }

    public int TotalCount { get; set; }

    public int TotalPages { get; set; }

    public bool HasPreviousPage { get; set; }

    public bool HasNextPage { get; set; }

    public int UnreadCount { get; set; }
}
