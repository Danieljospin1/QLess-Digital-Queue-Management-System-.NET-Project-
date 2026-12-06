using System;

namespace QLess.Api.DTOs.Employee;

public class EmployeeQueueActionResponse
{
    public int QueueId { get; set; }
    public int CounterId { get; set; }
    public string CounterName { get; set; } = string.Empty;
    public int CounterNumber { get; set; }

    public int ServiceId { get; set; }
    public string ServiceName { get; set; } = string.Empty;

    public DateTime QueueDate { get; set; }
    public string QueueStatus { get; set; } = string.Empty;

    public bool AlreadyExisted { get; set; }
}
