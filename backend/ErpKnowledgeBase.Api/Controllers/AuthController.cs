
using System.Net.Mail;
using ErpKnowledgeBase.Api.Data;
using ErpKnowledgeBase.Api.DTOs.Auth;
using ErpKnowledgeBase.Api.Entities;
using ErpKnowledgeBase.Api.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authentication;

namespace ErpKnowledgeBase.Api.Controllers;

/// <summary>
/// Handles employee account registration.
/// Login and other authentication endpoints will be added later.
/// </summary>
[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly UserManager<User> _userManager;
    private readonly ApplicationDbContext _dbContext;
    private readonly IConfiguration _configuration;
    private readonly SignInManager<User> _signInManager;

    public AuthController(
        UserManager<User> userManager,
        SignInManager<User> signInManager,
        ApplicationDbContext dbContext,
        IConfiguration configuration)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _dbContext = dbContext;
        _configuration = configuration;
    }

    // =====================================================
    // POST /api/auth/register
    // =====================================================

    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<IActionResult> Register(
        [FromBody] RegisterRequestDto request)
    {
        var email = request.Email.Trim();
        var fullName = request.FullName.Trim();

        // 1. Validate the employee's work email.
        var allowedDomain = _configuration[
            "Registration:WorkEmailDomain"]?.Trim().TrimStart('@');

        if (string.IsNullOrWhiteSpace(allowedDomain))
        {
            throw new InvalidOperationException(
                "Work email domain is not configured.");
        }

        if (!MailAddress.TryCreate(email, out var address) ||
            !string.Equals(
                address.Address,
                email,
                StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(
                address.Host,
                allowedDomain,
                StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest(new
            {
                Message = "A valid company work email is required."
            });
        }

        // 2. Check whether the email is already registered.
        var existingUser = await _userManager.FindByEmailAsync(email);

        if (existingUser != null)
        {
            return Conflict(new
            {
                Message = "An account with this email already exists."
            });
        }

        // 3. Create a pending account.
        var user = new User
        {
            UserName = email,
            Email = email,
            FullName = fullName,
            EmailConfirmed = false,
            AccountStatus = AccountStatus.Pending,
            CreatedAtUtc = DateTime.UtcNow
        };

        // 4. Save the user and registration request atomically.
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync();

        var result = await _userManager.CreateAsync(
            user,
            request.Password);

        if (!result.Succeeded)
        {
            return BadRequest(new
            {
                Message = "Registration failed.",
                Errors = result.Errors.Select(e => e.Description)
            });
        }

        // 5. Create the manager approval request.
        var registrationRequest = new RegistrationRequest
        {
            RequesterUserId = user.Id,
            Status = RegistrationRequestStatus.Pending,
            SubmittedAtUtc = DateTime.UtcNow
        };

        _dbContext.RegistrationRequests.Add(registrationRequest);

        // 6. Record the registration event.
        _dbContext.AuditLogs.Add(new AuditLog
        {
            ActorUserId = user.Id,
            Action = "RegistrationSubmitted",
            TargetType = "User",
            TargetId = user.Id,
            Outcome = "Success",
            OccurredAtUtc = DateTime.UtcNow
        });

        await _dbContext.SaveChangesAsync();
        await transaction.CommitAsync();

        // 7. Return a response without sensitive information.
        return Accepted(new
        {
            Message = "Registration submitted. Awaiting manager approval.",
            Status = "Pending"
        });
    }



// =====================================================
// POST /api/auth/login
// =====================================================

/// <summary>
/// Authenticates an active employee or manager.
/// Returns an ASP.NET Core Identity bearer token.
/// </summary>
[HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login(
    [FromBody] LoginRequestDto request)
    {
        // 1. Normalize the email input.
        var email = request.Email.Trim();

        // 2. Find the account.
        var user = await _userManager.FindByEmailAsync(email);

        if (user == null)
        {
            return Unauthorized(new
            {
                Message = "Invalid credentials or account unavailable."
            });
        }

        // 3. Validate the password and enforce lockout.
        var result = await _signInManager.CheckPasswordSignInAsync(
            user,
            request.Password,
            lockoutOnFailure: true);

        if (!result.Succeeded)
        {
            return Unauthorized(new
            {
                Message = "Invalid credentials or account unavailable."
            });
        }

        // 4. Block pending, rejected, and deactivated users.
        if (user.AccountStatus != AccountStatus.Active)
        {
            return Unauthorized(new
            {
                Message = "Invalid credentials or account unavailable."
            });
        }

        // 5. Ensure the account has an authorized role.
        var roles = await _userManager.GetRolesAsync(user);

        if (!roles.Contains("Employee") &&
            !roles.Contains("Manager"))
        {
            return Unauthorized(new
            {
                Message = "Invalid credentials or account unavailable."
            });
        }

        // 6. Build the authenticated principal,
        // including Identity role claims.
        var principal =
            await _signInManager.CreateUserPrincipalAsync(user);

        // 7. Issue the Identity bearer token.
        // The authentication handler writes the token JSON response.
        await HttpContext.SignInAsync(
            IdentityConstants.BearerScheme,
            principal);

        return new EmptyResult();
    }


    // =====================================================
    // GET /api/auth/me
    // =====================================================

    /// <summary>
    /// Returns basic information for the authenticated user.
    /// </summary>
    [HttpGet("me")]
    [Authorize(Policy = "ActiveStaffRole")]
    public async Task<IActionResult> GetCurrentUser()
    {
        var user = await _userManager.GetUserAsync(User);

        if (user == null)
        {
            return Unauthorized();
        }

        var roles = await _userManager.GetRolesAsync(user);

        return Ok(new
        {
            user.Id,
            user.FullName,
            user.Email,
            AccountStatus = user.AccountStatus.ToString(),
            Roles = roles
        });
    }
}

