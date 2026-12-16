
using ErpKnowledgeBase.Api.Data;
using ErpKnowledgeBase.Api.DTOs.Manager.AuditLogs;
using ErpKnowledgeBase.Api.DTOs.Manager.Dashboard;
using ErpKnowledgeBase.Api.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ErpKnowledgeBase.Api.Controllers;

[ApiController]
[Route("api/manager/dashboard")]
[Authorize(Policy = "ManagerOnly")]
public class ManagerDashboardController : ControllerBase
{
    private readonly ApplicationDbContext _dbContext;

    private const int ActivityDays = 7;

    private const int RecentActivityLimit = 10;


    public ManagerDashboardController(
        ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }


    // =====================================================
    // GET /api/manager/dashboard
    // =====================================================

    /// <summary>
    /// Returns administrative statistics and recent
    /// activity for authorized managers.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetDashboard(
        CancellationToken cancellationToken)
    {
        Response.Headers["Cache-Control"] =
            "private, no-store";

        var now = DateTime.UtcNow;


        // =================================================
        // 1. Identify employee accounts.
        // Exclude managers, including dual-role accounts.
        // =================================================

        var employeeRoleIds = _dbContext.Roles

            .Where(r => r.NormalizedName == "EMPLOYEE")

            .Select(r => r.Id);


        var managerRoleIds = _dbContext.Roles

            .Where(r => r.NormalizedName == "MANAGER")

            .Select(r => r.Id);


        var employeeQuery = _dbContext.Users

            .AsNoTracking()

            .Where(u =>

                _dbContext.UserRoles.Any(ur =>

                    ur.UserId == u.Id &&

                    employeeRoleIds.Contains(ur.RoleId))

                &&

                !_dbContext.UserRoles.Any(ur =>

                    ur.UserId == u.Id &&

                    managerRoleIds.Contains(ur.RoleId))
            );


        // =================================================
        // 2. Calculate employee statistics.
        // =================================================

        var employeeCounts = await employeeQuery

            .GroupBy(u => u.AccountStatus)

            .Select(g => new
            {
                Status = g.Key,

                Count = g.Count()
            })

            .ToListAsync(cancellationToken);


        var activeEmployees = employeeCounts

            .FirstOrDefault(c =>
                c.Status == AccountStatus.Active)

            ?.Count ?? 0;


        var deactivatedEmployees = employeeCounts

            .FirstOrDefault(c =>
                c.Status == AccountStatus.Deactivated)

            ?.Count ?? 0;


        // =================================================
        // 3. Count pending registrations.
        // =================================================

        var pendingRegistrations =
            await _dbContext.RegistrationRequests

                .AsNoTracking()

                .CountAsync(r =>

                    r.Status ==
                        RegistrationRequestStatus.Pending,

                    cancellationToken);


        // =================================================
        // 4. Identify current published cases.
        // =================================================

        var publishedCasesQuery = _dbContext.Cases

            .AsNoTracking()

            .Where(c =>

                c.CurrentPublishedRevisionId != null &&

                c.CurrentPublishedRevision!
                    .PublishedVersionNumber != null &&

                c.CurrentPublishedRevision!
                    .PublishedAtUtc != null);


        // =================================================
        // 5. Calculate published cases by ERP module.
        // =================================================

        var casesByModule = await publishedCasesQuery

            .GroupBy(c => new
            {
                c.CurrentPublishedRevision!.ModuleId,

                ModuleName =
                    c.CurrentPublishedRevision.Module.Name,

                ModuleArabicName =
                    c.CurrentPublishedRevision.Module.ArabicName
            })

            .Select(g => new ModuleStatisticsDto
            {
                ModuleId = g.Key.ModuleId,

                ModuleName = g.Key.ModuleName,

                ModuleArabicName = g.Key.ModuleArabicName,

                CaseCount = g.Count()
            })

            .OrderByDescending(m => m.CaseCount)

            .ThenBy(m => m.ModuleName)

            .ThenBy(m => m.ModuleId)

            .ToListAsync(cancellationToken);


        var publishedCases = casesByModule

            .Sum(m => m.CaseCount);


        // =================================================
        // 6. Calculate edit request statistics.
        // =================================================

        var editRequestCounts =
            await _dbContext.CaseEditRequests

                .AsNoTracking()

                .GroupBy(r => r.Status)

                .Select(g => new
                {
                    Status = g.Key,

                    Count = g.Count(),

                    OutdatedCount = g.Count(r =>

                        r.Status ==
                            CaseEditRequestStatus.Pending

                        &&

                        r.BaseRevisionId !=
                            r.Case.CurrentPublishedRevisionId)
                })

                .ToListAsync(cancellationToken);


        var pendingRequests = editRequestCounts

            .FirstOrDefault(r =>

                r.Status ==
                    CaseEditRequestStatus.Pending);


        var editRequestStatistics =
            new EditRequestStatisticsDto
            {
                Pending =
                    pendingRequests?.Count ?? 0,

                Approved =
                    editRequestCounts

                        .FirstOrDefault(r =>

                            r.Status ==
                                CaseEditRequestStatus.Approved)

                        ?.Count ?? 0,

                Rejected =
                    editRequestCounts

                        .FirstOrDefault(r =>

                            r.Status ==
                                CaseEditRequestStatus.Rejected)

                        ?.Count ?? 0,

                OutdatedPending =
                    pendingRequests?.OutdatedCount ?? 0
            };


        // =================================================
        // 7. Define the seven-day activity window.
        // Today plus the previous six UTC calendar days.
        // =================================================

        var activityStartUtc = now.Date

            .AddDays(-(ActivityDays - 1));


        // =================================================
        // 8. Aggregate recorded daily activity.
        // =================================================

        var dailyRows = await _dbContext.AuditLogs

            .AsNoTracking()

            .Where(a =>

                a.OccurredAtUtc >= activityStartUtc &&

                a.OccurredAtUtc <= now &&

                a.Outcome == "Success" &&

                (
                    a.Action == "CaseCreated" ||

                    a.Action == "CaseUpdated" ||

                    a.Action == "CaseUpdatedByManager" ||

                    a.Action == "EditRequestSubmitted" ||

                    a.Action == "EditRequestApproved" ||

                    a.Action == "EditRequestRejected"
                )
            )

            .GroupBy(a => new
            {
                Date = a.OccurredAtUtc.Date,

                a.Action
            })

            .Select(g => new
            {
                g.Key.Date,

                g.Key.Action,

                Count = g.Count()
            })

            .ToListAsync(cancellationToken);


        // =================================================
        // 9. Fill days without activity with zero values.
        // =================================================

        var dailyActivity = new List<DailyActivityDto>();


        for (var i = 0; i < ActivityDays; i++)
        {
            var date = activityStartUtc.AddDays(i);


            var dayRows = dailyRows

                .Where(r => r.Date == date)

                .ToList();


            dailyActivity.Add(
                new DailyActivityDto
                {
                    Date = DateOnly.FromDateTime(date),

                    CasesCreated = dayRows

                        .Where(r =>
                            r.Action == "CaseCreated")

                        .Sum(r => r.Count),


                    CasesUpdated = dayRows

                        .Where(r =>

                            r.Action == "CaseUpdated" ||

                            r.Action ==
                                "CaseUpdatedByManager")

                        .Sum(r => r.Count),


                    EditRequestsSubmitted = dayRows

                        .Where(r =>

                            r.Action ==
                                "EditRequestSubmitted")

                        .Sum(r => r.Count),


                    EditRequestsApproved = dayRows

                        .Where(r =>

                            r.Action ==
                                "EditRequestApproved")

                        .Sum(r => r.Count),


                    EditRequestsRejected = dayRows

                        .Where(r =>

                            r.Action ==
                                "EditRequestRejected")

                        .Sum(r => r.Count)
                });
        }


        // =================================================
        // 10. Retrieve the latest audit activity.
        // =================================================

        var recentActivity = await _dbContext.AuditLogs

            .AsNoTracking()

            .Where(a => a.OccurredAtUtc <= now)

            .OrderByDescending(a => a.OccurredAtUtc)

            .ThenByDescending(a => a.AuditLogId)

            .Take(RecentActivityLimit)

            .Select(a => new AuditLogListItemDto
            {
                AuditLogId = a.AuditLogId,

                ActorUserId = a.ActorUserId,

                ActorName = a.Actor != null
                    ? a.Actor.FullName
                    : null,

                ActorEmail = a.Actor != null
                    ? a.Actor.Email
                    : null,

                Action = a.Action,

                TargetType = a.TargetType,

                TargetId = a.TargetId,

                Outcome = a.Outcome,

                OccurredAtUtc = a.OccurredAtUtc
            })

            .ToListAsync(cancellationToken);


        foreach (var activity in recentActivity)
        {
            activity.OccurredAtUtc =
                DateTime.SpecifyKind(
                    activity.OccurredAtUtc,
                    DateTimeKind.Utc);
        }


        // =================================================
        // 11. Build the dashboard response.
        // =================================================

        var response = new ManagerDashboardDto
        {
            GeneratedAtUtc = now,

            Summary = new DashboardSummaryDto
            {
                ActiveEmployees = activeEmployees,

                DeactivatedEmployees =
                    deactivatedEmployees,

                PendingRegistrations =
                    pendingRegistrations,

                PublishedCases = publishedCases
            },

            EditRequests = editRequestStatistics,

            CasesByModule = casesByModule,

            DailyActivity = dailyActivity,

            RecentActivity = recentActivity
        };


        return Ok(response);
    }
}
