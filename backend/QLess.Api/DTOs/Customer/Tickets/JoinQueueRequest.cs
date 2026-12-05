using System.ComponentModel.DataAnnotations;

namespace QLess.Api.DTOs.Customer.Tickets;

public class JoinQueueRequest
{
    [Range(1, int.MaxValue)]
    public int BranchId { get; set; }

    [Range(1, int.MaxValue)]
    public int ServiceId { get; set; }

    [Required]
    [RegularExpression(
        "^(REMOTE|ONSITE)$",
        ErrorMessage = "JoinMethod must be REMOTE or ONSITE.")]
    public string JoinMethod { get; set; } = "ONSITE";
}