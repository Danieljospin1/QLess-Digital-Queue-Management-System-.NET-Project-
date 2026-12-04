using System.ComponentModel.DataAnnotations;

namespace QLess.Api.DTOs.Auth;

public class MfaEnrollmentVerificationRequest
{
    [Required]
    public string EnrollmentToken { get; set; } = string.Empty;

    public string? OnboardingToken { get; set; }

    [Required]
    [RegularExpression(@"^\d{6}$")]
    public string Code { get; set; } = string.Empty;
}