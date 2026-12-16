
using ErpKnowledgeBase.Api.DTOs.Manager.AuditLogs;

namespace ErpKnowledgeBase.Api.DTOs.Manager.Dashboard;

/// <summary>
/// Represents the manager's administrative dashboard.
/// </summary>
public class ManagerDashboardDto
{
    public DateTime GeneratedAtUtc { get; set; }

    public DashboardSummaryDto Summary { get; set; }
        = new();

    public EditRequestStatisticsDto EditRequests { get; set; }
        = new();

    public List<ModuleStatisticsDto> CasesByModule { get; set; }
        = new();

    public List<DailyActivityDto> DailyActivity { get; set; }
        = new();

    public List<AuditLogListItemDto> RecentActivity { get; set; }
        = new();
}


/// <summary>
/// Main dashboard summary cards.
/// </summary>
public class DashboardSummaryDto
{
    public int ActiveEmployees { get; set; }

    public int DeactivatedEmployees { get; set; }

    public int PendingRegistrations { get; set; }

    public int PublishedCases { get; set; }
}


/// <summary>
/// Current edit request status distribution.
/// </summary>
public class EditRequestStatisticsDto
{
    public int Pending { get; set; }

    public int Approved { get; set; }

    public int Rejected { get; set; }

    public int OutdatedPending { get; set; }

    public int Total => Pending + Approved + Rejected;
}


/// <summary>
/// Published case distribution by ERP module.
/// </summary>
public class ModuleStatisticsDto
{
    public int ModuleId { get; set; }

    public string ModuleName { get; set; }
        = string.Empty;

    public string? ModuleArabicName { get; set; }

    public int CaseCount { get; set; }
}


/// <summary>
/// Recorded team activity for a UTC calendar day.
/// </summary>
public class DailyActivityDto
{
    public DateOnly Date { get; set; }

    public int CasesCreated { get; set; }

    public int CasesUpdated { get; set; }

    public int EditRequestsSubmitted { get; set; }

    public int EditRequestsApproved { get; set; }

    public int EditRequestsRejected { get; set; }
}
