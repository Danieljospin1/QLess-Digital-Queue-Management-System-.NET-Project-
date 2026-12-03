
using System.ComponentModel.DataAnnotations;

namespace QLess.Api.DTOs.Admin.Services;

public class ServiceRequest
{
    [Required]
    [StringLength(150, MinimumLength = 2)]
    public string ServiceName { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }

    [Range(1, int.MaxValue)]
    public int EstimatedDuration { get; set; }
}
