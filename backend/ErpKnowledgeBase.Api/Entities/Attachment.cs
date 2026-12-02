
namespace ErpKnowledgeBase.Api.Entities;

public class Attachment
{
    public int AttachmentId { get; set; }

    public int RevisionId { get; set; }
    public CaseRevision Revision { get; set; } = null!;

    public byte[] FileContent { get; set; } = Array.Empty<byte>();

    public string DisplayFileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }

    public string UploadedByUserId { get; set; } = string.Empty;
    public User UploadedBy { get; set; } = null!;

    public DateTime UploadedAtUtc { get; set; } = DateTime.UtcNow;

    public string? Checksum { get; set; }
}
