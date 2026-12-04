
using System.Collections.Generic;

namespace QLess.Api.DTOs.Admin;

public class AdminDashboardOverviewResponse
{
    public OrganizationOverview Organization { get; set; } = new();

    public DashboardSummary Summary { get; set; } = new();

    public List<ServiceQueueOverview> Services { get; set; } = new();
}

public class OrganizationOverview
{
    public int OrganizationId { get; set; }
    public string OrganizationName { get; set; } = string.Empty;
}

public class DashboardSummary
{
    public int TotalServices { get; set; }
    public int ActiveServices { get; set; }
    public int TotalEmployees { get; set; }

    public int TotalTicketsToday { get; set; }
    public int WaitingCustomers { get; set; }
    public int CurrentlyServing { get; set; }
    public int CompletedToday { get; set; }
    public int CancelledToday { get; set; }

    public int RemoteTicketsToday { get; set; }
    public int OnsiteTicketsToday { get; set; }
}

public class ServiceQueueOverview
{
    public int ServiceId { get; set; }
    public string ServiceName { get; set; } = string.Empty;
    public bool IsActive { get; set; }

    public string QueueStatus { get; set; } = "NOT_STARTED";

    public int WaitingCount { get; set; }
    public int ServingCount { get; set; }
    public int CompletedCount { get; set; }
}
