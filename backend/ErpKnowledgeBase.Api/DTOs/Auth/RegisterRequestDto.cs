
using System.ComponentModel.DataAnnotations;

namespace ErpKnowledgeBase.Api.DTOs.Auth;

/// <summary>
/// Information submitted by an employee during registration.
/// </summary>
public class RegisterRequestDto
{
    [Required]
    [StringLength(200, MinimumLength = 2)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required]
    public string Password { get; set; } = string.Empty;
}
