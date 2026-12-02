
using System.Security.Claims;
using ErpKnowledgeBase.Api.Entities;
using ErpKnowledgeBase.Api.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;

namespace ErpKnowledgeBase.Api.Authorization;

/// <summary>
/// Validates current account status, security stamp,
/// and role assignments for protected requests.
/// </summary>
public class ActiveAccountHandler
    : AuthorizationHandler<ActiveAccountRequirement>
{
    private readonly UserManager<User> _userManager;
    private readonly SignInManager<User> _signInManager;

    public ActiveAccountHandler(
        UserManager<User> userManager,
        SignInManager<User> signInManager)
    {
        _userManager = userManager;
        _signInManager = signInManager;
    }

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        ActiveAccountRequirement requirement)
    {
        // 1. Require an authenticated identity.
        if (context.User.Identity?.IsAuthenticated != true)
        {
            return;
        }

        // 2. Validate the token's security stamp against
        // the current value stored in the database.
        var user = await _signInManager
            .ValidateSecurityStampAsync(context.User);

        if (user == null)
        {
            context.Fail();
            return;
        }

        // 3. Block inactive accounts.
        if (user.AccountStatus != AccountStatus.Active)
        {
            context.Fail();
            return;
        }

        // 4. Read current database role assignments.
        var currentRoles = await _userManager
            .GetRolesAsync(user);

        // 5. Read the roles contained in the token.
        var tokenRoles = context.User
            .FindAll(_userManager.Options.ClaimsIdentity.RoleClaimType)
            .Select(claim => claim.Value)
            .ToHashSet(StringComparer.Ordinal);

        // 6. Reject tokens with outdated role assignments.
        if (!tokenRoles.SetEquals(currentRoles))
        {
            context.Fail();
            return;
        }

        // 7. All account authorization checks passed.
        context.Succeed(requirement);
    }
}
