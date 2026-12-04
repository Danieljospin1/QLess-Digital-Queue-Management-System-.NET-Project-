

using BCrypt.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using QLess.Api.Data;
using QLess.Api.DTOs.Admin.Employees;
using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using QLess.Api.Services;

namespace QLess.Api.Controllers;

[ApiController]
[Route("api/admin/employees")]
[Authorize(Roles = "ADMIN")]
public class AdminEmployeesController : ControllerBase
{
    private readonly DbConnectionFactory _connectionFactory;
    private readonly MfaEnrollmentTokenService _enrollmentTokenService;
    private readonly ILogger<AdminEmployeesController> _logger;

    public AdminEmployeesController(
        DbConnectionFactory connectionFactory,
        MfaEnrollmentTokenService enrollmentTokenService,
        ILogger<AdminEmployeesController> logger)
    {
        _connectionFactory = connectionFactory;
        _enrollmentTokenService = enrollmentTokenService;
        _logger = logger;
    }

    private bool TryGetOrganizationId(out int organizationId)
    {
        var claim = User.FindFirst("organizationId")?.Value;

        return int.TryParse(claim, out organizationId);
    }

    // POST: api/admin/employees
    [HttpPost]
    public async Task<IActionResult> CreateEmployee(
        [FromBody] CreateEmployeeRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetOrganizationId(out int organizationId))
        {
            return Unauthorized(new
            {
                message = "Organization information is missing from your account."
            });
        }

        var email = request.Email.Trim().ToLowerInvariant();

        var passwordHash = BCrypt.Net.BCrypt.HashPassword(
    request.TemporaryPassword,
    workFactor: 12
);

        var enrollmentToken = MfaEnrollmentTokenService.GenerateToken();

        try
        {
            await using var connection =
                _connectionFactory.CreateConnection();

            await connection.OpenAsync(cancellationToken);

            await using var transaction =
                (SqlTransaction)await connection.BeginTransactionAsync(
                    cancellationToken
                );

            try
            {
                const string insertEmployeeSql = """
                    
                    INSERT INTO dbo.Users
                    (
                        FullName,
                        Email,
                        PhoneNumber,
                        PasswordHash,
                        Role,
                        OrganizationId,
                        MustChangePassword
                    )
                    OUTPUT INSERTED.UserId
                    VALUES
                    (
                        @FullName,
                        @Email,
                        @PhoneNumber,
                        @PasswordHash,
                        'EMPLOYEE',
                        @OrganizationId,
                        1
                    );
                    
                    """;

                int employeeId;

                await using (var command = new SqlCommand(
                    insertEmployeeSql,
                    connection,
                    transaction))
                {
                    command.Parameters.AddWithValue(
                        "@FullName",
                        request.FullName.Trim()
                    );

                    command.Parameters.AddWithValue(
                        "@Email",
                        email
                    );

                    command.Parameters.AddWithValue(
                        "@PhoneNumber",
                        (object?)request.PhoneNumber?.Trim()
                            ?? DBNull.Value
                    );

                    command.Parameters.AddWithValue(
                        "@PasswordHash",
                        passwordHash
                    );

                    command.Parameters.AddWithValue(
                        "@OrganizationId",
                        organizationId
                    );

                    employeeId = (int)(await command.ExecuteScalarAsync(
                        cancellationToken
                    ))!;
                }

                await _enrollmentTokenService.CreateSessionAsync(
     connection,
     transaction,
     employeeId,
     enrollmentToken,
     cancellationToken,
     expirationMinutes: 1440
 );

                await transaction.CommitAsync(cancellationToken);

                return Created(
                    $"/api/admin/employees/{employeeId}",
                    new CreateEmployeeResponse
                    {
                        UserId = employeeId,
                        FullName = request.FullName.Trim(),
                        Email = email,
                        EnrollmentToken = enrollmentToken,
                        EnrollmentExpiresAt = DateTime.UtcNow.AddHours(24)
                    }
                );
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                throw;
            }
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            return Conflict(new
            {
                message = "An account with this email address already exists."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to create employee for organization {OrganizationId}",
                organizationId
            );

            return StatusCode(500, new
            {
                message = "An error occurred while creating the employee."
            });
        }
    }

    // GET: api/admin/employees
    [HttpGet]
    public async Task<IActionResult> GetEmployees(
        CancellationToken cancellationToken)
    {
        if (!TryGetOrganizationId(out int organizationId))
        {
            return Unauthorized(new
            {
                message = "Organization information is missing from your account."
            });
        }

        const string sql = """
            SELECT
                UserId,
                FullName,
                Email,
                PhoneNumber,
                IsActive,
                MfaEnabled,
                CreatedAt
            FROM dbo.Users
            WHERE OrganizationId = @OrganizationId
              AND Role = 'EMPLOYEE'
            ORDER BY CreatedAt DESC;
            """;

        var employees = new List<EmployeeResponse>();

        await using var connection =
            _connectionFactory.CreateConnection();

        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(sql, connection);

        command.Parameters.AddWithValue(
            "@OrganizationId",
            organizationId
        );

        await using var reader = await command.ExecuteReaderAsync(
            cancellationToken
        );

        while (await reader.ReadAsync(cancellationToken))
        {
            employees.Add(new EmployeeResponse
            {
                UserId = reader.GetInt32(0),
                FullName = reader.GetString(1),
                Email = reader.GetString(2),
                PhoneNumber = reader.IsDBNull(3)
                    ? null
                    : reader.GetString(3),
                IsActive = reader.GetBoolean(4),
                MfaEnabled = reader.GetBoolean(5),
                CreatedAt = reader.GetDateTime(6)
            });
        }

        return Ok(employees);
    }


    // PUT: api/admin/employees/{employeeId}
    [HttpPut("{employeeId:int}")]
    public async Task<IActionResult> UpdateEmployee(
        int employeeId,
        [FromBody] UpdateEmployeeRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetOrganizationId(out int organizationId))
        {
            return Unauthorized(new
            {
                message = "Organization information is missing from your account."
            });
        }

        const string sql = """
        UPDATE dbo.Users
        SET
            FullName = @FullName,
            PhoneNumber = @PhoneNumber
        WHERE UserId = @EmployeeId
          AND OrganizationId = @OrganizationId
          AND Role = 'EMPLOYEE';

        SELECT @@ROWCOUNT;
        """;

        try
        {
            await using var connection =
                _connectionFactory.CreateConnection();

            await connection.OpenAsync(cancellationToken);

            await using var command = new SqlCommand(sql, connection);

            command.Parameters.AddWithValue(
                "@FullName",
                request.FullName.Trim()
            );

            command.Parameters.AddWithValue(
                "@PhoneNumber",
                (object?)request.PhoneNumber?.Trim() ?? DBNull.Value
            );

            command.Parameters.AddWithValue(
                "@EmployeeId",
                employeeId
            );

            command.Parameters.AddWithValue(
                "@OrganizationId",
                organizationId
            );

            int rowsAffected = (int)await command.ExecuteScalarAsync(
                cancellationToken
            )!;

            if (rowsAffected == 0)
            {
                return NotFound(new
                {
                    message = "Employee not found in your organization."
                });
            }

            return Ok(new
            {
                message = "Employee information updated successfully."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to update employee {EmployeeId}",
                employeeId
            );

            return StatusCode(500, new
            {
                message = "An error occurred while updating the employee."
            });
        }
    }


    // PATCH: api/admin/employees/{employeeId}/deactivate
    [HttpPatch("{employeeId:int}/deactivate")]
    public async Task<IActionResult> DeactivateEmployee(
        int employeeId,
        CancellationToken cancellationToken)
    {
        if (!TryGetOrganizationId(out int organizationId))
        {
            return Unauthorized(new
            {
                message = "Organization information is missing from your account."
            });
        }

        const string sql = """
        UPDATE dbo.Users
        SET IsActive = 0
        WHERE UserId = @EmployeeId
          AND OrganizationId = @OrganizationId
          AND Role = 'EMPLOYEE'
          AND IsActive = 1;

        SELECT @@ROWCOUNT;
        """;

        try
        {
            await using var connection =
                _connectionFactory.CreateConnection();

            await connection.OpenAsync(cancellationToken);

            await using var command = new SqlCommand(sql, connection);

            command.Parameters.AddWithValue("@EmployeeId", employeeId);
            command.Parameters.AddWithValue("@OrganizationId", organizationId);

            int rowsAffected = (int)await command.ExecuteScalarAsync(
                cancellationToken
            )!;

            if (rowsAffected == 0)
            {
                return NotFound(new
                {
                    message = "Active employee not found in your organization."
                });
            }

            return Ok(new
            {
                message = "Employee deactivated successfully."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to deactivate employee {EmployeeId}",
                employeeId
            );

            return StatusCode(500, new
            {
                message = "An error occurred while deactivating the employee."
            });
        }
    }


    // PATCH: api/admin/employees/{employeeId}/activate
    [HttpPatch("{employeeId:int}/activate")]
    public async Task<IActionResult> ActivateEmployee(
        int employeeId,
        CancellationToken cancellationToken)
    {
        if (!TryGetOrganizationId(out int organizationId))
        {
            return Unauthorized(new
            {
                message = "Organization information is missing from your account."
            });
        }

        const string sql = """
        UPDATE dbo.Users
        SET IsActive = 1
        WHERE UserId = @EmployeeId
          AND OrganizationId = @OrganizationId
          AND Role = 'EMPLOYEE'
          AND IsActive = 0;

        SELECT @@ROWCOUNT;
        """;

        try
        {
            await using var connection =
                _connectionFactory.CreateConnection();

            await connection.OpenAsync(cancellationToken);

            await using var command = new SqlCommand(sql, connection);

            command.Parameters.AddWithValue("@EmployeeId", employeeId);
            command.Parameters.AddWithValue("@OrganizationId", organizationId);

            int rowsAffected = (int)await command.ExecuteScalarAsync(
                cancellationToken
            )!;

            if (rowsAffected == 0)
            {
                return NotFound(new
                {
                    message = "Inactive employee not found in your organization."
                });
            }

            return Ok(new
            {
                message = "Employee reactivated successfully."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to reactivate employee {EmployeeId}",
                employeeId
            );

            return StatusCode(500, new
            {
                message = "An error occurred while reactivating the employee."
            });
        }
    }


}
