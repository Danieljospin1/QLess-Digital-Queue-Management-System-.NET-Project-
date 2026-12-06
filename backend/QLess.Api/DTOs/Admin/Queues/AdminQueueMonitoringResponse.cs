namespace QLess.Api.DTOs.Admin.Queues;

public class AdminQueueMonitoringResponse
{
    public int QueueId { get; set; }
    public DateTime QueueDate { get; set; }
    public string QueueStatus { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }

    public int CounterId { get; set; }
    public string CounterName { get; set; } = string.Empty;
    public int CounterNumber { get; set; }

    public int BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;

    public int ServiceId { get; set; }
    public string ServiceName { get; set; } = string.Empty;

    public int? EmployeeId { get; set; }
    public string? EmployeeName { get; set; }

    public int TotalTickets { get; set; }
    public int WaitingCount { get; set; }
    public int CalledCount { get; set; }
    public int CompletedCount { get; set; }
    public int CancelledCount { get; set; }
    public int SkippedCount { get; set; }
}