using System.ComponentModel.DataAnnotations;

namespace QLess.Api.DTOs.Admin.EmployeeServices;

public class AssignEmployeeServiceRequest
{
	[Range(1, int.MaxValue)]
	public int ServiceId { get; set; }
}