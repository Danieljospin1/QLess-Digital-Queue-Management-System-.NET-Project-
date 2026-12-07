using System.ComponentModel.DataAnnotations;

namespace QLess.Api.DTOs.Employee;

// Email, branch, role and status are managed by the administrator
// and cannot be changed through the employee's own profile.
public class UpdateEmployeeProfileRequest
{
    [Required]
    [StringLength(150, MinimumLength = 2)]
    public string FullName { get; set; } = string.Empty;

    [Phone]
    [StringLength(20)]
    public string? PhoneNumber { get; set; }
}
