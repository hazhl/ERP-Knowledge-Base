
using ErpKnowledgeBase.Api.Data;
using ErpKnowledgeBase.Api.DTOs.Notifications;
using ErpKnowledgeBase.Api.Entities;
using ErpKnowledgeBase.Api.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ErpKnowledgeBase.Api.Controllers;

/// <summary>
/// Manages personal notifications for authenticated,
/// active employees and managers.
/// </summary>
[ApiController]
[Route("api/notifications")]
[Authorize(Policy = "ActiveStaffRole")]
public class NotificationsController : ControllerBase
{
    private readonly ApplicationDbContext _dbContext;

    private readonly UserManager<User> _userManager;

    public NotificationsController(
        ApplicationDbContext dbContext,
        UserManager<User> userManager)
    {
        _dbContext = dbContext;
        _userManager = userManager;
    }


    // =====================================================
    // GET /api/notifications
    // =====================================================

    /// <summary>
    /// Returns a paginated collection of the authenticated
    /// user's personal notifications.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetNotifications(
        [FromQuery] bool unreadOnly = false,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        // 1. Validate pagination.

        if (page < 1)
        {
            return BadRequest(new
            {
                Message =
                    "Page must be greater than or equal to 1."
            });
        }

        if (pageSize < 1 || pageSize > 100)
        {
            return BadRequest(new
            {
                Message =
                    "Page size must be between 1 and 100."
            });
        }

        var offset = ((long)page - 1) * pageSize;

        if (offset > int.MaxValue)
        {
            return BadRequest(new
            {
                Message =
                    "The requested page is too large."
            });
        }


        // 2. Identify the authenticated recipient.

        var userId = _userManager.GetUserId(User);

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }


        // 3. Restrict all queries to personal notifications.

        var personalQuery = _dbContext.Notifications
            .AsNoTracking()
            .Where(n =>
                n.RecipientUserId == userId);


        // 4. Count all unread personal notifications,
        // regardless of the selected filter or page.

        var unreadCount = await personalQuery
            .CountAsync(n => n.ReadAtUtc == null);


        // 5. Apply the optional unread-only filter.

        var query = personalQuery;

        if (unreadOnly)
        {
            query = query.Where(n =>
                n.ReadAtUtc == null);
        }


        // 6. Count matching notifications.

        var totalCount = await query.CountAsync();


        // 7. Retrieve the requested page.
        // Newest notifications appear first.

        var records = await query

            .OrderByDescending(n => n.CreatedAtUtc)

            .ThenByDescending(n => n.NotificationId)

            .Skip((int)offset)

            .Take(pageSize)

            .Select(n => new
            {
                n.NotificationId,

                n.Type,

                n.EditRequestId,

                n.RevisionId,

                n.CreatedAtUtc,

                n.ReadAtUtc,


                // Case associated with the notification.

                CaseId =
                    n.EditRequest != null
                        ? (int?)n.EditRequest.CaseId
                        : n.Revision != null
                            ? n.Revision.CaseId
                            : null,


                // Use the associated revision title,
                // rather than the latest case title.

                CaseTitle =
                    n.EditRequest != null
                        ? n.EditRequest.ProposedRevision.Title
                        : n.Revision != null
                            ? n.Revision.Title
                            : null,


                // Manager feedback for decision notifications.

                DecisionNote =
                    n.EditRequest != null
                        ? n.EditRequest.DecisionNote
                        : null,


                // Published version associated
                // with this notification.

                PublishedVersionNumber =
                    n.Type ==
                        NotificationType.EditRequestApproved &&
                    n.EditRequest != null

                        ? n.EditRequest.ProposedRevision
                            .PublishedVersionNumber

                        : n.Type ==
                            NotificationType.CaseUpdatedByManager &&
                          n.Revision != null

                            ? n.Revision.PublishedVersionNumber

                            : null
            })

            .ToListAsync();


        // 8. Generate safe notification display messages.

        var notifications = records.Select(n =>
        {
            var display = GetNotificationDisplay(n.Type);

            return new NotificationDto
            {
                NotificationId =
                    n.NotificationId,

                Type =
                    n.Type.ToString(),

                Title =
                    display.Title,

                Message =
                    display.Message,

                CaseTitle =
                    n.CaseTitle,

                DecisionNote =
                    n.DecisionNote,

                CaseId =
                    n.CaseId,

                EditRequestId =
                    n.EditRequestId,

                RevisionId =
                    n.RevisionId,

                PublishedVersionNumber =
                    n.PublishedVersionNumber,

                CreatedAtUtc =
                    n.CreatedAtUtc,

                ReadAtUtc =
                    n.ReadAtUtc
            };
        }).ToList();


        // 9. Calculate pagination information.

        var totalPages = (int)Math.Ceiling(
            totalCount / (double)pageSize);


        // 10. Return the personal notification inbox.

        return Ok(new PaginatedNotificationsResponseDto
        {
            Items = notifications,

            Page = page,

            PageSize = pageSize,

            TotalCount = totalCount,

            TotalPages = totalPages,

            HasPreviousPage =
                page > 1 && totalPages > 0,

            HasNextPage =
                page < totalPages,

            UnreadCount =
                unreadCount
        });
    }


    // =====================================================
    // NOTIFICATION DISPLAY MESSAGES
    // =====================================================

    /// <summary>
    /// Generates standard notification text without
    /// exposing author or reviewer identities.
    /// </summary>
    private static (string Title, string Message)
        GetNotificationDisplay(NotificationType type)
    {
        return type switch
        {
            NotificationType.EditRequestApproved =>
                (
                    "Edit request approved",
                    "Your proposed changes have been approved and published."
                ),

            NotificationType.EditRequestRejected =>
                (
                    "Edit request rejected",
                    "Your proposed changes have been rejected. Review the manager's feedback."
                ),

            NotificationType.CaseUpdatedByManager =>
                (
                    "Case updated by manager",
                    "A manager has published a new revision of your case."
                ),

            _ =>
                (
                    "Notification",
                    "You have a new knowledge base notification."
                )
        };
    }

    // =====================================================
    // GET /api/notifications/unread-count
    // =====================================================

    /// <summary>
    /// Returns the total number of unread notifications
    /// belonging to the authenticated user.
    /// </summary>
    [HttpGet("unread-count")]
    public async Task<IActionResult> GetUnreadCount()
    {
        // 1. Identify the authenticated recipient.

        var userId = _userManager.GetUserId(User);

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }


        // 2. Count unread personal notifications.

        var unreadCount = await _dbContext.Notifications
            .AsNoTracking()
            .CountAsync(n =>
                n.RecipientUserId == userId &&
                n.ReadAtUtc == null);


        // 3. Return the unread count.

        return Ok(new UnreadNotificationCountDto
        {
            UnreadCount = unreadCount
        });
    }


    // =====================================================
    // PATCH /api/notifications/{id}/read
    // =====================================================

    /// <summary>
    /// Marks an individual personal notification as read.
    /// Repeated requests preserve the original read timestamp.
    /// </summary>
    [HttpPatch("{id:int}/read")]
    public async Task<IActionResult> MarkNotificationAsRead(int id)
    {
        // 1. Validate the notification ID.

        if (id <= 0)
        {
            return BadRequest(new
            {
                Message = "Invalid notification ID."
            });
        }


        // 2. Identify the authenticated recipient.

        var userId = _userManager.GetUserId(User);

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }


        // 3. Restrict access to the user's own notifications.

        var personalQuery = _dbContext.Notifications
            .Where(n => n.RecipientUserId == userId);

        var notificationQuery = personalQuery
            .Where(n => n.NotificationId == id);


        // 4. Mark the notification as read only if
        // it has not already been read.

        var readAtUtc = DateTime.UtcNow;

        await notificationQuery

            .Where(n => n.ReadAtUtc == null)

            .ExecuteUpdateAsync(setters => setters

                .SetProperty(
                    n => n.ReadAtUtc,
                    (DateTime?)readAtUtc));


        // 5. Retrieve the actual stored timestamp.
        // This also verifies ownership and existence.

        var notification = await notificationQuery
            .AsNoTracking()
            .Select(n => new
            {
                n.NotificationId,
                n.ReadAtUtc
            })
            .SingleOrDefaultAsync();

        if (notification == null)
        {
            return NotFound(new
            {
                Message = "Notification not found."
            });
        }


        // 6. Retrieve the remaining unread count.

        var unreadCount = await personalQuery
            .CountAsync(n => n.ReadAtUtc == null);


        // 7. Return the updated notification status.

        return Ok(new MarkNotificationReadResponseDto
        {
            NotificationId =
                notification.NotificationId,

            ReadAtUtc =
                notification.ReadAtUtc!.Value,

            UnreadCount =
                unreadCount
        });
    }

    // =====================================================
    // PATCH /api/notifications/read-all
    // =====================================================

    /// <summary>
    /// Marks all unread notifications belonging to
    /// the authenticated user as read.
    /// </summary>
    [HttpPatch("read-all")]
    public async Task<IActionResult> MarkAllNotificationsAsRead()
    {
        // 1. Identify the authenticated recipient.

        var userId = _userManager.GetUserId(User);

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }


        // 2. Restrict access to personal notifications.

        var personalQuery = _dbContext.Notifications
            .Where(n => n.RecipientUserId == userId);


        // 3. Generate a shared read timestamp.

        var readAtUtc = DateTime.UtcNow;


        // 4. Mark all unread personal notifications as read.
        // Previously read notifications remain unchanged.

        var updatedCount = await personalQuery

            .Where(n => n.ReadAtUtc == null)

            .ExecuteUpdateAsync(setters => setters

                .SetProperty(
                    n => n.ReadAtUtc,
                    (DateTime?)readAtUtc));


        // 5. Retrieve the remaining unread count.
        // New notifications may have arrived concurrently.

        var unreadCount = await personalQuery
            .CountAsync(n => n.ReadAtUtc == null);


        // 6. Return the operation result.

        return Ok(new MarkAllNotificationsReadResponseDto
        {
            UpdatedCount = updatedCount,

            UnreadCount = unreadCount
        });
    }



}
