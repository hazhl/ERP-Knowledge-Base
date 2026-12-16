
using ErpKnowledgeBase.Api.Data;
using ErpKnowledgeBase.Api.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ErpKnowledgeBase.Api.Setup;
using ErpKnowledgeBase.Api.Authorization;
using Microsoft.AspNetCore.Authorization;
using ErpKnowledgeBase.Api.Services.Search;
using ErpKnowledgeBase.Api.Services.Attachments;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddScoped<SearchQueryExpansionService>();
builder.Services.AddScoped<SearchQueryExpansionService>();
builder.Services.AddScoped<CaseSearchService>();
builder.Services.AddScoped<AttachmentValidationService>();

// =====================================================
// 1. DATABASE CONFIGURATION
// =====================================================

// Connect Entity Framework Core to SQL Server.
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection")
    )
);

// =====================================================
// 2. ASP.NET CORE IDENTITY
// =====================================================

// Configure user management and password requirements.
builder.Services
    .AddIdentityCore<User>(options =>
    {
        // Password requirements
        options.Password.RequiredLength = 10;
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = true;

        // Account lockout settings
        options.Lockout.DefaultLockoutTimeSpan =
            TimeSpan.FromMinutes(15);

        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.AllowedForNewUsers = true;

        // Require unique email addresses.
        options.User.RequireUniqueEmail = true;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddSignInManager()
    .AddDefaultTokenProviders();

// =====================================================
// 3. AUTHENTICATION
// =====================================================

// Authenticate API requests using ASP.NET Core Identity
// bearer tokens. Login endpoints will be implemented later.
builder.Services
    .AddAuthentication(IdentityConstants.BearerScheme)
    .AddBearerToken(IdentityConstants.BearerScheme);

// =====================================================
// 4. AUTHORIZATION
// =====================================================

// Define role-based access policies.

builder.Services.AddScoped<
    IAuthorizationHandler,
    ActiveAccountHandler>();

builder.Services.AddAuthorization(options =>
{
    // Default policy for endpoints using [Authorize].
    options.DefaultPolicy = new AuthorizationPolicyBuilder(
        IdentityConstants.BearerScheme)
        .RequireAuthenticatedUser()
        .AddRequirements(new ActiveAccountRequirement())
        .Build();

    // Manager-only endpoints require an active manager.
    options.AddPolicy("ManagerOnly", new AuthorizationPolicyBuilder(
        IdentityConstants.BearerScheme)
        .RequireAuthenticatedUser()
        .RequireRole("Manager")
        .AddRequirements(new ActiveAccountRequirement())
        .Build());

    // Shared endpoints require an active employee or manager.
    options.AddPolicy("ActiveStaffRole", new AuthorizationPolicyBuilder(
        IdentityConstants.BearerScheme)
        .RequireAuthenticatedUser()
        .RequireRole("Employee", "Manager")
        .AddRequirements(new ActiveAccountRequirement())
        .Build());

    // Apply active-account checks to endpoints by default.
    options.FallbackPolicy = options.DefaultPolicy;
});


// =====================================================
// 5. API SERVICES
// =====================================================

// Register API controllers.
builder.Services.AddControllers();

// Enable OpenAPI document generation.
builder.Services.AddOpenApi();

var app = builder.Build();

// =====================================================
// ONE-TIME INITIAL MANAGER SETUP
// =====================================================

// Run only when explicitly requested from the CLI.
// Never expose this operation through an HTTP endpoint.
if (args.Length == 1 &&
    args[0] == "--seed-first-manager")
{
    await InitialManagerSeeder.RunAsync(app.Services);
    return;
}

// =====================================================
// 6. HTTP REQUEST PIPELINE
// =====================================================

// Expose OpenAPI documentation in development only.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Redirect HTTP requests to HTTPS where configured.
app.UseHttpsRedirection();

// Authenticate the incoming user.
app.UseAuthentication();

// Check whether the authenticated user has permission.
app.UseAuthorization();

// Map API controller endpoints.
app.MapControllers();

app.Run();
