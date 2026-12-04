
using System;

namespace QLess.Api.DTOs.Employee;

public class EmployeeCurrentQueueResponse
{
    public int CounterId { get; set; }
    public string CounterName { get; set; } = string.Empty;
    public int CounterNumber { get; set; }

    public int ServiceId { get; set; }
    public string ServiceName { get; set; } = string.Empty;

    public bool HasQueueToday { get; set; }

    public int? QueueId { get; set; }
    public DateTime? QueueDate { get; set; }
    public string? QueueStatus { get; set; }

    public int TotalTickets { get; set; }
    public int WaitingTickets { get; set; }
    public int CalledTickets { get; set; }
    public int ServingTickets { get; set; }
    public int CompletedTickets { get; set; }
    public int SkippedTickets { get; set; }
    public int CancelledTickets { get; set; }
}
