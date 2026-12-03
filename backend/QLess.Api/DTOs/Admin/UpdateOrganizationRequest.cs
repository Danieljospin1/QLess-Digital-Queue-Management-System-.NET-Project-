
using System.ComponentModel.DataAnnotations;

namespace QLess.Api.DTOs.Admin;

public class UpdateOrganizationRequest
{
    [Required]
    [StringLength(150, MinimumLength = 2)]
    public string OrganizationName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [StringLength(150)]
    public string Email { get; set; } = string.Empty;

    [StringLength(20)]
    public string? PhoneNumber { get; set; }

    [StringLength(250)]
    public string? Address { get; set; }

    [Required]
    [StringLength(100)]
    public string TimeZoneId { get; set; } = "Africa/Kigali";
}
