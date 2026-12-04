using System;

namespace QLess.Api.DTOs.Admin.Employees;

public class CreateEmployeeResponse
{
    public int UserId { get; set; }

    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string EnrollmentToken { get; set; } = string.Empty;

    public DateTime EnrollmentExpiresAt { get; set; }

    public int BranchId { get; set; }
}