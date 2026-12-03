using System.ComponentModel.DataAnnotations;

namespace QLess.backend.QLess.Api.DTOs.Organizations
{
    public class RegisterOrganizationRequest
    {
        // Organization information

        [Required]
        [StringLength(150, MinimumLength = 2)]
        public string OrganizationName { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        [StringLength(150)]
        public string OrganizationEmail { get; set; } = string.Empty;

        [StringLength(20)]
        public string? OrganizationPhoneNumber { get; set; }

        [StringLength(250)]
        public string? OrganizationAddress { get; set; }

        [StringLength(100)]
        public string TimeZoneId { get; set; } = "Africa/Kigali";


        // Administrator information

        [Required]
        [StringLength(150, MinimumLength = 2)]
        public string AdminName { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        [StringLength(150)]
        public string AdminEmail { get; set; } = string.Empty;

        [Required]
        [MinLength(12)]
        public string AdminPassword { get; set; } = string.Empty;

        [StringLength(20)]
        public string? AdminPhoneNumber { get; set; }
    }
}
