
using System.ComponentModel.DataAnnotations;

namespace QLess.Api.DTOs.Admin.Branches;

public class UpdateBranchRequest
{
    [Required]
    [StringLength(150, MinimumLength = 2)]
    public string BranchName { get; set; } = string.Empty;

    [StringLength(250)]
    public string? Address { get; set; }

    [StringLength(20)]
    public string? PhoneNumber { get; set; }
}
