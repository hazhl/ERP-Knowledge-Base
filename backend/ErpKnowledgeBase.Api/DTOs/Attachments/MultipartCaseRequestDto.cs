
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace ErpKnowledgeBase.Api.DTOs.Attachments;

/// <summary>
/// Represents case documentation and attachments
/// submitted together in a multipart request.
/// </summary>
public class MultipartCaseRequestDto
{
    [Required]
    public string Documentation { get; set; }
        = string.Empty;

    public List<IFormFile> Files { get; set; }
        = new();
}
