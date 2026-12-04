using System;

namespace QLess.Api.DTOs.Admin.Employees;

public class EmployeeResponse
{
    public int UserId { get; set; }

    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string? PhoneNumber { get; set; }

    public bool IsActive { get; set; }

    public bool MfaEnabled { get; set; }

    public DateTime CreatedAt { get; set; }

    public int BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
}