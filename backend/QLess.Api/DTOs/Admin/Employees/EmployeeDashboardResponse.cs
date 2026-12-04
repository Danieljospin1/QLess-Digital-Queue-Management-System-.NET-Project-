
namespace QLess.Api.DTOs.Employee;

public class EmployeeDashboardResponse
{
    public int UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }

    public int BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public bool BranchIsActive { get; set; }

    public int? CounterId { get; set; }
    public string? CounterName { get; set; }
    public int? CounterNumber { get; set; }
    public bool? CounterIsActive { get; set; }

    public int? ServiceId { get; set; }
    public string? ServiceName { get; set; }
    public bool? ServiceIsActive { get; set; }
}
