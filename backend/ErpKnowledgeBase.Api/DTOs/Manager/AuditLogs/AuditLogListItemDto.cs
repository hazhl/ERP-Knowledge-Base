
namespace ErpKnowledgeBase.Api.DTOs.Manager.AuditLogs;

/// <summary>
/// Represents a summary of an audit event
/// visible to authorized managers.
/// </summary>
public class AuditLogListItemDto
{
    public long AuditLogId { get; set; }


    // Actor information

    public string? ActorUserId { get; set; }

    public string? ActorName { get; set; }

    public string? ActorEmail { get; set; }


    // Audit event information

    public string Action { get; set; }
        = string.Empty;

    public string TargetType { get; set; }
        = string.Empty;

    public string TargetId { get; set; }
        = string.Empty;

    public string Outcome { get; set; }
        = string.Empty;


    // Timestamp

    public DateTime OccurredAtUtc { get; set; }
}
