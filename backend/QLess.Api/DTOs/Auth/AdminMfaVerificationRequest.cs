using System.ComponentModel.DataAnnotations;

namespace QLess.Api.DTOs.Auth;

public class AdminMfaVerificationRequest
{
    [Required]
    public string LoginChallengeToken { get; set; } = string.Empty;

    [Required]
    [RegularExpression(@"^\d{6}$")]
    public string Code { get; set; } = string.Empty;
}