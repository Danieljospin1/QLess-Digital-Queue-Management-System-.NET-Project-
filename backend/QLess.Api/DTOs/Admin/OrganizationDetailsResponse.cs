
using System;

namespace QLess.Api.DTOs.Admin;

public class OrganizationDetailsResponse
{
	public int OrganizationId { get; set; }
	public string OrganizationName { get; set; } = string.Empty;
	public string Email { get; set; } = string.Empty;
	public string? PhoneNumber { get; set; }
	public string? Address { get; set; }
	public string TimeZoneId { get; set; } = string.Empty;
	public DateTime CreatedAt { get; set; }
}
