
namespace ErpKnowledgeBase.Api.Services.Attachments.Models;

/// <summary>
/// Represents a validated attachment ready
/// for storage in a documentation revision.
/// </summary>
public class ValidatedAttachment
{
    public string DisplayFileName { get; set; }
        = string.Empty;

    public string ContentType { get; set; }
        = string.Empty;

    public byte[] FileContent { get; set; }
        = Array.Empty<byte>();

    public long SizeBytes { get; set; }

    public string Checksum { get; set; }
        = string.Empty;
}
