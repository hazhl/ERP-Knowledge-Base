
using ErpKnowledgeBase.Api.Data;
using ErpKnowledgeBase.Api.Entities;
using ErpKnowledgeBase.Api.Enums;
using ErpKnowledgeBase.Api.Services.Attachments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ErpKnowledgeBase.Api.Controllers;

[ApiController]
[Route("api/attachments")]
[Authorize(Policy = "ActiveStaffRole")]
public class AttachmentsController : ControllerBase
{
    private readonly ApplicationDbContext _dbContext;

    private readonly UserManager<User> _userManager;


    public AttachmentsController(
        ApplicationDbContext dbContext,
        UserManager<User> userManager)
    {
        _dbContext = dbContext;

        _userManager = userManager;
    }


    // =====================================================
    // GET /api/attachments/{id}/download
    // =====================================================

    /// <summary>
    /// Downloads an attachment belonging to an accessible
    /// published or proposed documentation revision.
    /// </summary>
    [HttpGet("{id:int}/download")]
    public Task<IActionResult> DownloadAttachment(
        int id,
        CancellationToken cancellationToken)
    {
        return GetAttachmentAsync(
            id,
            inlinePreview: false,
            cancellationToken);
    }


    // =====================================================
    // GET /api/attachments/{id}/preview
    // =====================================================

    /// <summary>
    /// Returns an authorized image for inline preview.
    /// Only supported image formats can be displayed.
    /// </summary>
    [HttpGet("{id:int}/preview")]
    public Task<IActionResult> PreviewAttachment(
        int id,
        CancellationToken cancellationToken)
    {
        return GetAttachmentAsync(
            id,
            inlinePreview: true,
            cancellationToken);
    }


    // =====================================================
    // SHARED ATTACHMENT RETRIEVAL
    // =====================================================

    private async Task<IActionResult> GetAttachmentAsync(
        int id,
        bool inlinePreview,
        CancellationToken cancellationToken)
    {
        // Prevent caching of protected attachment responses.

        Response.Headers["Cache-Control"] =
            "private, no-store";

        Response.Headers["X-Content-Type-Options"] =
            "nosniff";


        // 1. Validate attachment identifier.

        if (id <= 0)
        {
            return BadRequest(new
            {
                Message = "Invalid attachment ID."
            });
        }


        // 2. Identify the authenticated user.

        var userId = _userManager.GetUserId(User);

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var isManager = User.IsInRole("Manager");


        // 3. Build the authorized attachment query.

        var query = _dbContext.Attachments

            .AsNoTracking()

            .Where(a => a.AttachmentId == id)

            .Where(a =>

                // Published revisions are accessible
                // to all active employees and managers.

                (
                    a.Revision.PublishedVersionNumber != null &&

                    a.Revision.PublishedAtUtc != null &&

                    a.Revision.Case
                        .CurrentPublishedRevisionId != null &&

                    a.Revision.Case.CurrentPublishedRevision!
                        .PublishedVersionNumber != null &&

                    a.Revision.Case.CurrentPublishedRevision!
                        .PublishedAtUtc != null
                )

                ||

                // Unpublished proposals are accessible
                // only to their requester and managers.

                (
                    a.Revision.PublishedVersionNumber == null &&

                    a.Revision.PublishedAtUtc == null &&

                    _dbContext.CaseEditRequests.Any(e =>

                        e.ProposedRevisionId == a.RevisionId &&

                        e.CaseId == a.Revision.CaseId &&

                        (
                            e.Status ==
                                CaseEditRequestStatus.Pending

                            ||

                            e.Status ==
                                CaseEditRequestStatus.Rejected
                        )

                        &&

                        (
                            isManager ||

                            e.RequestedByUserId == userId
                        )
                    )
                )
            );


        // 4. Retrieve authorized metadata first.

        var metadata = await query

            .Select(a => new
            {
                a.AttachmentId,

                a.DisplayFileName,

                a.ContentType,

                a.SizeBytes
            })

            .FirstOrDefaultAsync(cancellationToken);


        // Return the same response for missing
        // and inaccessible attachments.

        if (metadata == null)
        {
            return NotFound(new
            {
                Message = "Attachment not found."
            });
        }


        // 5. Validate inline preview support.

        var extension = Path.GetExtension(
            metadata.DisplayFileName);

        var supportsPreview =

            AttachmentRules.TryGetContentType(
                extension,
                out var expectedContentType)

            &&

            AttachmentRules.SupportsInlinePreview(
                expectedContentType)

            &&

            string.Equals(
                metadata.ContentType,
                expectedContentType,
                StringComparison.OrdinalIgnoreCase);


        if (inlinePreview && !supportsPreview)
        {
            return StatusCode(
                StatusCodes.Status415UnsupportedMediaType,
                new
                {
                    Message =
                        "Inline preview is only supported " +
                        "for approved image formats."
                });
        }


        // 6. Reject invalid stored file sizes.

        if (metadata.SizeBytes <= 0 ||

            metadata.SizeBytes >
                AttachmentRules.MaxFileSizeBytes)
        {
            return Problem(
                statusCode:
                    StatusCodes.Status500InternalServerError,

                title:
                    "The stored attachment is unavailable.");
        }


        // 7. Retrieve the actual binary file content.
        // Repeat the authorization predicate.

        var content = await query

            .Where(a =>
                a.SizeBytes == metadata.SizeBytes &&

                a.ContentType == metadata.ContentType &&

                a.DisplayFileName ==
                    metadata.DisplayFileName)

            .Select(a => a.FileContent)

            .FirstOrDefaultAsync(cancellationToken);


        if (content == null)
        {
            return NotFound(new
            {
                Message = "Attachment not found."
            });
        }


        // 8. Verify the recorded binary size.

        if (content.LongLength != metadata.SizeBytes)
        {
            return Problem(
                statusCode:
                    StatusCodes.Status500InternalServerError,

                title:
                    "The stored attachment is unavailable.");
        }


        // 9. Return an inline image preview.

        if (inlinePreview)
        {
            Response.Headers["Content-Disposition"] =
                "inline";

            return File(
                content,
                expectedContentType);
        }


        // 10. Return a downloadable file.
        // Force download instead of browser execution.

        return File(
            content,

            "application/octet-stream",

            metadata.DisplayFileName);
    }
}
