using System.ComponentModel.DataAnnotations;

namespace QLess.Api.DTOs.Employee;

public class ChangeEmployeePasswordRequest
{
    [Required]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required]
    [StringLength(100, MinimumLength = 12)]
    public string NewPassword { get; set; } = string.Empty;
}
