
namespace QLess.Api.DTOs.Admin.Counters;

public class CounterResponse
{
    public int CounterId { get; set; }
    public string CounterName { get; set; } = string.Empty;
    public int CounterNumber { get; set; }

    public int ServiceId { get; set; }
    public string ServiceName { get; set; } = string.Empty;

    public int BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;

    public int? AssignedStaffId { get; set; }
    public string? AssignedStaffName { get; set; }

    public bool IsActive { get; set; }
}
