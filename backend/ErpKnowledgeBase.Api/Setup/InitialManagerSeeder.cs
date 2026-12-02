
using ErpKnowledgeBase.Api.Data;
using ErpKnowledgeBase.Api.Entities;
using ErpKnowledgeBase.Api.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ErpKnowledgeBase.Api.Setup;

/// <summary>
/// Provisions the first manager through a one-time CLI command.
/// This service must never be exposed as a public API endpoint.
/// </summary>
public static class InitialManagerSeeder
{
    public static async Task RunAsync(IServiceProvider services)
    {
        // Read credentials from temporary environment variables.
        var email = Environment.GetEnvironmentVariable(
            "ERPKB_MANAGER_EMAIL")?.Trim();

        var fullName = Environment.GetEnvironmentVariable(
            "ERPKB_MANAGER_NAME")?.Trim();

        var password = Environment.GetEnvironmentVariable(
            "ERPKB_MANAGER_PASSWORD");

        if (string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(fullName) ||
            string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                "Manager email, name, and password are required.");
        }

        using var scope = services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<User>>();

        var roleManager = scope.ServiceProvider
            .GetRequiredService<RoleManager<IdentityRole>>();

        // Ensure the database is ready.
        if (!await db.Database.CanConnectAsync() ||
            (await db.Database.GetPendingMigrationsAsync()).Any())
        {
            throw new InvalidOperationException(
                "The database must be accessible and fully migrated.");
        }

        // Use one transaction for all setup changes.
        await using var transaction =
            await db.Database.BeginTransactionAsync();

        // Never provision another manager through this setup.
        if (await roleManager.RoleExistsAsync("Manager"))
        {
            var existingManagers =
                await userManager.GetUsersInRoleAsync("Manager");

            if (existingManagers.Count > 0)
            {
                throw new InvalidOperationException(
                    "A manager already exists. Initial setup is disabled.");
            }
        }

        // Never promote an existing account through setup.
        if (await userManager.FindByEmailAsync(email) != null)
        {
            throw new InvalidOperationException(
                "An account already exists with this email.");
        }

        // Create application roles when missing.
        foreach (var roleName in new[] { "Employee", "Manager" })
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                var roleResult = await roleManager.CreateAsync(
                    new IdentityRole(roleName));

                EnsureSuccess(roleResult);
            }
        }

        // Create the initial manager.
        // The operator must verify ownership of the work email.
        var manager = new User
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = fullName,
            AccountStatus = AccountStatus.Active,
            CreatedAtUtc = DateTime.UtcNow
        };

        // Identity securely hashes the password.
        var createResult =
            await userManager.CreateAsync(manager, password);

        EnsureSuccess(createResult);

        // Assign the Manager role.
        var roleAssignment =
            await userManager.AddToRoleAsync(manager, "Manager");

        EnsureSuccess(roleAssignment);

        // Record initial provisioning in the audit log.
        db.AuditLogs.Add(new AuditLog
        {
            ActorUserId = manager.Id,
            Action = "InitialManagerProvisioned",
            TargetType = "User",
            TargetId = manager.Id,
            Outcome = "Success",
            OccurredAtUtc = DateTime.UtcNow,
            Metadata = "Initial manager created through CLI setup."
        });

        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        Console.WriteLine(
            "Initial manager provisioned successfully.");
    }

    private static void EnsureSuccess(IdentityResult result)
    {
        if (result.Succeeded)
            return;

        var errors = string.Join(
            "; ",
            result.Errors.Select(e => e.Description));

        throw new InvalidOperationException(
            $"Identity operation failed: {errors}");
    }
}
