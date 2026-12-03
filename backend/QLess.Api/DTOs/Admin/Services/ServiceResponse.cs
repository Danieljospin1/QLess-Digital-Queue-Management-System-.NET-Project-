
using System;

namespace QLess.Api.DTOs.Admin.Services;

public class ServiceResponse
{
    public int ServiceId { get; set; }
    public string ServiceName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int EstimatedDuration { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
}
