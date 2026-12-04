
using System.ComponentModel.DataAnnotations;

namespace QLess.Api.DTOs.Admin.Counters;

public class CounterRequest
{
    [Required]
    [StringLength(100, MinimumLength = 2)]
    public string CounterName { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int CounterNumber { get; set; }

    [Range(1, int.MaxValue)]
    public int ServiceId { get; set; }

    [Range(1, int.MaxValue)]
    public int BranchId { get; set; }

    public int? AssignedStaffId { get; set; }
}
