using System.ComponentModel.DataAnnotations;

namespace QLess.Api.DTOs.Auth;

public class RegisterCustomerRequest
{
    [Required]
    [StringLength(150, MinimumLength = 2)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [StringLength(150)]
    public string Email { get; set; } = string.Empty;

    [StringLength(20)]
    public string? PhoneNumber { get; set; }

    [Required]
    [MinLength(12)]
    public string Password { get; set; } = string.Empty;
}
