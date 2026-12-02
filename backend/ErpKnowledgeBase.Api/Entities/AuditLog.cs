
namespace ErpKnowledgeBase.Api.Entities;

public class AuditLog
{
    public long AuditLogId { get; set; }

    public string? ActorUserId { get; set; }
    public User? Actor { get; set; }

    public string Action { get; set; } = string.Empty;
    public string TargetType { get; set; } = string.Empty;
    public string TargetId { get; set; } = string.Empty;
    public string Outcome { get; set; } = string.Empty;

    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;

    // Safe metadata only — never passwords or tokens.
    public string? Metadata { get; set; }
}
