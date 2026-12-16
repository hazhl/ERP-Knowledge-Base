
namespace ErpKnowledgeBase.Api.Services.Attachments;

/// <summary>
/// Defines attachment limits and supported file formats.
/// </summary>
public static class AttachmentRules
{
    public const long MaxFileSizeBytes =
        10L * 1024 * 1024;

    public const long MaxTotalSizeBytes =
        50L * 1024 * 1024;

    public const int MaxAttachmentsPerRevision = 10;

    public const int MaxFileNameLength = 255;

    // Allows space for documentation JSON
    // and multipart request overhead.

    public const long MaxRequestSizeBytes =
        60L * 1024 * 1024;


    private static readonly Dictionary<string, string>
        AllowedContentTypes =
            new(StringComparer.OrdinalIgnoreCase)
            {
                [".png"] = "image/png",

                [".jpg"] = "image/jpeg",

                [".jpeg"] = "image/jpeg",

                [".webp"] = "image/webp",

                [".pdf"] = "application/pdf",

                [".txt"] = "text/plain",

                [".sql"] = "text/plain",

                [".docx"] =
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document",

                [".xlsx"] =
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
            };


    public static bool TryGetContentType(
        string extension,
        out string contentType)
    {
        if (AllowedContentTypes.TryGetValue(
            extension, out var value))
        {
            contentType = value;

            return true;
        }

        contentType = string.Empty;

        return false;
    }


    public static bool SupportsInlinePreview(
        string contentType)
    {
        return contentType is
            "image/png" or
            "image/jpeg" or
            "image/webp";
    }
}
