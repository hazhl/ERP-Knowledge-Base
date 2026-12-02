
using System.Security.Claims;
using ErpKnowledgeBase.Api.Data;
using ErpKnowledgeBase.Api.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace ErpKnowledgeBase.Api.Authorization;

/// <summary>
/// Allows protected access only to authenticated users
/// whose current database account status is Active.
/// </summary>
public class ActiveAccountHandler
    : AuthorizationHandler<ActiveAccountRequirement>
{
    private readonly ApplicationDbContext _dbContext;

    public ActiveAccountHandler(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        ActiveAccountRequirement requirement)
    {
        // Get the authenticated user's ID from the token.
        var userId = context.User.FindFirstValue(
            ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userId))
        {
            return;
        }

        // Always check the current account status in SQL Server.
        var isActive = await _dbContext.Users
            .AsNoTracking()
            .AnyAsync(user =>
                user.Id == userId &&
                user.AccountStatus == AccountStatus.Active);

        if (isActive)
        {
            context.Succeed(requirement);
        }
    }
}
