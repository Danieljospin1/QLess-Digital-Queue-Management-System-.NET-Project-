using System.ComponentModel.DataAnnotations;

namespace QLess.Api.DTOs.Admin.Employees;

public class CreateEmployeeRequest
{
    [Required]
    [StringLength(150, MinimumLength = 2)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [StringLength(150)]
    public string Email { get; set; } = string.Empty;

    [Phone]
    [StringLength(20)]
    public string? PhoneNumber { get; set; }

    [Required]
    [StringLength(100, MinimumLength = 8)]
    public string TemporaryPassword { get; set; } = string.Empty;

    [Required]
    [Range(1, int.MaxValue)]
    public int BranchId { get; set; }
}