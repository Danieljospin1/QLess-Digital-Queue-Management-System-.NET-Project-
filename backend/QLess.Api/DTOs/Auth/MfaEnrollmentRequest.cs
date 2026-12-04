using System.ComponentModel.DataAnnotations;

namespace QLess.Api.DTOs.Auth;

public class MfaEnrollmentRequest
{
    [Required]
    public string EnrollmentToken { get; set; } = string.Empty;

    public string? OnboardingToken { get; set; }
}