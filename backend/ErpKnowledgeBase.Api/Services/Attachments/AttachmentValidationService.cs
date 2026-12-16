
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using ErpKnowledgeBase.Api.Services.Attachments.Models;
using Microsoft.AspNetCore.Http;

namespace ErpKnowledgeBase.Api.Services.Attachments;

/// <summary>
/// Validates uploaded files before they are
/// associated with documentation revisions.
/// </summary>
public class AttachmentValidationService
{
    public async Task<List<ValidatedAttachment>> ValidateAsync(
        IReadOnlyCollection<IFormFile>? files,
        CancellationToken cancellationToken = default)
    {
        var validatedAttachments =
            new List<ValidatedAttachment>();

        if (files == null || files.Count == 0)
        {
            return validatedAttachments;
        }


        // 1. Validate the number of uploaded files.

        if (files.Count >
            AttachmentRules.MaxAttachmentsPerRevision)
        {
            throw new AttachmentValidationException(
                "A maximum of 10 attachments is allowed.");
        }


        long totalSize = 0;


        foreach (var file in files)
        {
            cancellationToken.ThrowIfCancellationRequested();


            // 2. Validate individual file size.

            if (file.Length <= 0)
            {
                throw new AttachmentValidationException(
                    "Empty attachments are not allowed.");
            }

            if (file.Length >
                AttachmentRules.MaxFileSizeBytes)
            {
                throw new AttachmentValidationException(
                    "An attachment cannot exceed 10 MiB.");
            }


            // 3. Validate the combined upload size.

            totalSize += file.Length;

            if (totalSize >
                AttachmentRules.MaxTotalSizeBytes)
            {
                throw new AttachmentValidationException(
                    "The combined attachment size " +
                    "cannot exceed 50 MiB.");
            }


            // 4. Sanitize and validate the filename.

            var fileName = SanitizeFileName(
                file.FileName);


            // 5. Validate the file extension.

            var extension = Path
                .GetExtension(fileName)
                .ToLowerInvariant();

            if (!AttachmentRules.TryGetContentType(
                extension,
                out var contentType))
            {
                throw new AttachmentValidationException(
                    $"The file format '{extension}' " +
                    "is not supported.");
            }


            // 6. Read the file using bounded buffering.

            var fileContent = await ReadFileAsync(
                file,
                cancellationToken);


            // 7. Validate the actual file content.

            if (!HasValidContent(
                extension,
                fileContent))
            {
                throw new AttachmentValidationException(
                    $"The file '{fileName}' does not " +
                    "match its expected file format.");
            }


            // 8. Generate the SHA-256 checksum.

            var checksum = Convert.ToHexString(
                SHA256.HashData(fileContent));


            // 9. Prepare the validated attachment.

            validatedAttachments.Add(
                new ValidatedAttachment
                {
                    DisplayFileName = fileName,

                    ContentType = contentType,

                    FileContent = fileContent,

                    SizeBytes = fileContent.LongLength,

                    Checksum = checksum
                });
        }

        return validatedAttachments;
    }


    private static string SanitizeFileName(
        string fileName)
    {
        // Remove any client-supplied directory path.

        var safeName = Path.GetFileName(
            fileName.Replace('\\', '/')).Trim();

        if (string.IsNullOrWhiteSpace(safeName) ||
            safeName is "." or "..")
        {
            throw new AttachmentValidationException(
                "The attachment filename is invalid.");
        }

        if (safeName.Length >
            AttachmentRules.MaxFileNameLength)
        {
            throw new AttachmentValidationException(
                "The attachment filename is too long.");
        }

        const string invalidCharacters = "<>:\"/\\|?*";

        if (safeName.Any(c =>
            char.IsControl(c) ||
            invalidCharacters.Contains(c)))
        {
            throw new AttachmentValidationException(
                "The attachment filename contains " +
                "invalid characters.");
        }

        if (safeName.EndsWith('.'))
        {
            throw new AttachmentValidationException(
                "The attachment filename is invalid.");
        }

        return safeName;
    }


    private static async Task<byte[]> ReadFileAsync(
        IFormFile file,
        CancellationToken cancellationToken)
    {
        await using var input =
            file.OpenReadStream();

        using var output =
            new MemoryStream((int)file.Length);

        var buffer = new byte[81920];

        int bytesRead;

        while ((bytesRead = await input.ReadAsync(
            buffer.AsMemory(),
            cancellationToken)) > 0)
        {
            if (output.Length + bytesRead >
                AttachmentRules.MaxFileSizeBytes)
            {
                throw new AttachmentValidationException(
                    "An attachment cannot exceed 10 MiB.");
            }

            await output.WriteAsync(
                buffer.AsMemory(0, bytesRead),
                cancellationToken);
        }

        if (output.Length == 0 ||
            output.Length != file.Length)
        {
            throw new AttachmentValidationException(
                "The attachment content size is invalid.");
        }

        return output.ToArray();
    }


    private static bool HasValidContent(
        string extension,
        byte[] content)
    {
        return extension switch
        {
            ".png" => HasSignature(
                content,
                new byte[]
                {
                    0x89, 0x50, 0x4E, 0x47,
                    0x0D, 0x0A, 0x1A, 0x0A
                }),

            ".jpg" or ".jpeg" => HasSignature(
                content,
                new byte[]
                {
                    0xFF, 0xD8, 0xFF
                }),

            ".webp" => IsWebP(content),

            ".pdf" => HasSignature(
                content,
                Encoding.ASCII.GetBytes("%PDF-")),

            ".txt" or ".sql" =>
                IsValidTextFile(content),

            ".docx" or ".xlsx" =>
                IsValidOfficeDocument(
                    extension,
                    content),

            _ => false
        };
    }


    private static bool HasSignature(
        byte[] content,
        byte[] signature)
    {
        return content.Length >= signature.Length &&

            content.AsSpan(0, signature.Length)
                .SequenceEqual(signature);
    }


    private static bool IsWebP(byte[] content)
    {
        if (content.Length < 12)
        {
            return false;
        }

        return content.AsSpan(0, 4)
                   .SequenceEqual("RIFF"u8)

            && content.AsSpan(8, 4)
                   .SequenceEqual("WEBP"u8);
    }


    private static bool IsValidTextFile(
        byte[] content)
    {
        try
        {
            // Reject invalid UTF-8 byte sequences.

            var encoding = new UTF8Encoding(
                encoderShouldEmitUTF8Identifier: false,
                throwOnInvalidBytes: true);

            var text = encoding.GetString(content);

            if (string.IsNullOrWhiteSpace(
                text.TrimStart('\uFEFF')))
            {
                return false;
            }


            // Reject unexpected binary control characters.

            return !text.Any(c =>
                char.IsControl(c) &&
                c != '\r' &&
                c != '\n' &&
                c != '\t');
        }
        catch (DecoderFallbackException)
        {
            return false;
        }
    }


    private static bool IsValidOfficeDocument(
        string extension,
        byte[] content)
    {
        if (!HasSignature(
            content,
            new byte[]
            {
                0x50, 0x4B, 0x03, 0x04
            }))
        {
            return false;
        }

        try
        {
            using var stream =
                new MemoryStream(content);

            using var archive =
                new ZipArchive(
                    stream,
                    ZipArchiveMode.Read);


            // Basic protection against unusually
            // large Office archive structures.

            if (archive.Entries.Count > 2000)
            {
                return false;
            }

            const long maxUncompressedSize =
                100L * 1024 * 1024;

            long totalUncompressedSize = 0;

            foreach (var entry in archive.Entries)
            {
                if (entry.Length >
                    maxUncompressedSize -
                    totalUncompressedSize)
                {
                    return false;
                }

                totalUncompressedSize += entry.Length;


                // Reject embedded VBA macro projects.

                if (entry.FullName.EndsWith(
                    "vbaProject.bin",
                    StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }


            // Verify the expected Office package entries.

            if (archive.GetEntry(
                "[Content_Types].xml") == null)
            {
                return false;
            }

            return extension switch
            {
                ".docx" =>
                    archive.GetEntry(
                        "word/document.xml") != null,

                ".xlsx" =>
                    archive.GetEntry(
                        "xl/workbook.xml") != null,

                _ => false
            };
        }
        catch (InvalidDataException)
        {
            return false;
        }
        catch (IOException)
        {
            return false;
        }
    }
}
