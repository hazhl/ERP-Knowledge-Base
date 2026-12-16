
namespace ErpKnowledgeBase.Api.Services.Attachments;

/// <summary>
/// Represents an attachment validation failure.
/// </summary>
public class AttachmentValidationException : Exception
{
    public AttachmentValidationException(string message)
        : base(message)
    {
    }
}
