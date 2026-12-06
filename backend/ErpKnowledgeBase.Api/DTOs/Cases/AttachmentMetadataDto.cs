
namespace ErpKnowledgeBase.Api.DTOs.Cases;

/// <summary>
/// Represents attachment information without
/// returning the actual binary file content.
/// </summary>
public class AttachmentMetadataDto
{
    public int AttachmentId { get; set; }

    public string DisplayFileName { get; set; }
        = string.Empty;

    public string ContentType { get; set; }
        = string.Empty;

    public long SizeBytes { get; set; }

    public DateTime UploadedAtUtc { get; set; }
}
