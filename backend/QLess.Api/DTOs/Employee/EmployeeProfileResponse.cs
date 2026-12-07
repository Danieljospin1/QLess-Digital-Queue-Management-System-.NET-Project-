using System;
using System.Collections.Generic;

namespace QLess.Api.DTOs.Employee;

public class EmployeeProfileResponse
{
    public int UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string Role { get; set; } = string.Empty;

    public bool IsActive { get; set; }
    public bool MfaEnabled { get; set; }
    public DateTime? MfaEnabledAt { get; set; }
    public DateTime CreatedAt { get; set; }

    public int OrganizationId { get; set; }
    public string OrganizationName { get; set; } = string.Empty;

    public int BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public string? BranchAddress { get; set; }
    public string? BranchPhoneNumber { get; set; }
    public bool BranchIsActive { get; set; }

    public int? CounterId { get; set; }
    public string? CounterName { get; set; }
    public int? CounterNumber { get; set; }
    public bool? CounterIsActive { get; set; }
    public string? CounterServiceName { get; set; }

    public List<EmployeeProfileServiceResponse> AssignedServices { get; set; } = new();
}

public class EmployeeProfileServiceResponse
{
    public int ServiceId { get; set; }
    public string ServiceName { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTime AssignedAt { get; set; }
}
