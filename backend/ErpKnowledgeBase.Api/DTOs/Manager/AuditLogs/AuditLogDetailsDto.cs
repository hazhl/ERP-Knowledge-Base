
namespace ErpKnowledgeBase.Api.DTOs.Manager.AuditLogs;

/// <summary>
/// Represents the complete details of an
/// individual audit event.
/// </summary>
public class AuditLogDetailsDto : AuditLogListItemDto
{
    public string? Metadata { get; set; }
}
