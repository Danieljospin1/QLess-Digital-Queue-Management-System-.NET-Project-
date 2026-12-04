
using System;

namespace QLess.Api.DTOs.Admin.Branches;

public class BranchResponse
{
    public int BranchId { get; set; }

    public int OrganizationId { get; set; }

    public string BranchName { get; set; } = string.Empty;

    public string? Address { get; set; }

    public string? PhoneNumber { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedAt { get; set; }

    public int EmployeeCount { get; set; }

    public int CounterCount { get; set; }
}
