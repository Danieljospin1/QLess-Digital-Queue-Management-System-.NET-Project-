
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using QLess.Api.Data;
using QLess.Api.DTOs.Admin.EmployeeServices;
using System;
using System.Collections.Generic;
using System.Data;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;

namespace QLess.Api.Controllers;

[ApiController]
[Authorize(Roles = "ADMIN")]
[Route("api/admin")]
public class AdminEmployeeServicesController : ControllerBase
{
    private readonly DbConnectionFactory _dbConnectionFactory;
    private readonly ILogger<AdminEmployeeServicesController> _logger;

    public AdminEmployeeServicesController(
        DbConnectionFactory dbConnectionFactory,
        ILogger<AdminEmployeeServicesController> logger)
    {
        _dbConnectionFactory = dbConnectionFactory;
        _logger = logger;
    }

    // GET: api/admin/employee-services
    [HttpGet("employee-services")]
    public async Task<IActionResult> GetAllAssignments(
        CancellationToken cancellationToken)
    {
        if (!TryGetAdminContext(out int organizationId, out _))
            return Forbid();

        const string sql = """
            SELECT
                es.EmployeeServiceId,
                es.EmployeeUserId,
                u.FullName AS EmployeeName,
                u.Email AS EmployeeEmail,
                es.ServiceId,
                s.ServiceName,
                es.AssignedByUserId,
                es.AssignedAt
            FROM dbo.EmployeeServices es
            INNER JOIN dbo.Users u
                ON u.UserId = es.EmployeeUserId
            INNER JOIN dbo.Services s
                ON s.ServiceId = es.ServiceId
            WHERE es.OrganizationId = @OrganizationId
            ORDER BY es.AssignedAt DESC;
            """;

        try
        {
            await using var connection =
                _dbConnectionFactory.CreateConnection();

            await connection.OpenAsync(cancellationToken);

            await using var command = new SqlCommand(sql, connection);

            command.Parameters.Add(
                "@OrganizationId", SqlDbType.Int).Value = organizationId;

            var assignments = new List<object>();

            await using var reader =
                await command.ExecuteReaderAsync(cancellationToken);

            while (await reader.ReadAsync(cancellationToken))
            {
                assignments.Add(new
                {
                    employeeServiceId = reader.GetInt32(
                        reader.GetOrdinal("EmployeeServiceId")),

                    employeeUserId = reader.GetInt32(
                        reader.GetOrdinal("EmployeeUserId")),

                    employeeName = reader.GetString(
                        reader.GetOrdinal("EmployeeName")),

                    employeeEmail = reader.GetString(
                        reader.GetOrdinal("EmployeeEmail")),

                    serviceId = reader.GetInt32(
                        reader.GetOrdinal("ServiceId")),

                    serviceName = reader.GetString(
                        reader.GetOrdinal("ServiceName")),

                    assignedByUserId = reader.GetInt32(
                        reader.GetOrdinal("AssignedByUserId")),

                    assignedAt = reader.GetDateTime(
                        reader.GetOrdinal("AssignedAt"))
                });
            }

            return Ok(assignments);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving employee-service assignments.");

            return StatusCode(500, new
            {
                message = "An error occurred while retrieving assignments."
            });
        }
    }

    // GET: api/admin/employees/{employeeId}/services
    [HttpGet("employees/{employeeId:int}/services")]
    public async Task<IActionResult> GetEmployeeServices(
        int employeeId,
        CancellationToken cancellationToken)
    {
        if (!TryGetAdminContext(out int organizationId, out _))
            return Forbid();

        const string employeeSql = """
            SELECT COUNT(1)
            FROM dbo.Users
            WHERE UserId = @EmployeeUserId
              AND OrganizationId = @OrganizationId
              AND Role = 'EMPLOYEE';
            """;

        const string servicesSql = """
            SELECT
                es.EmployeeServiceId,
                es.ServiceId,
                s.ServiceName,
                s.Description,
                s.EstimatedDuration,
                s.IsActive,
                es.AssignedAt
            FROM dbo.EmployeeServices es
            INNER JOIN dbo.Services s
                ON s.ServiceId = es.ServiceId
            WHERE es.EmployeeUserId = @EmployeeUserId
              AND es.OrganizationId = @OrganizationId
            ORDER BY s.ServiceName;
            """;

        try
        {
            await using var connection =
                _dbConnectionFactory.CreateConnection();

            await connection.OpenAsync(cancellationToken);

            await using (var employeeCommand =
                new SqlCommand(employeeSql, connection))
            {
                employeeCommand.Parameters.Add(
                    "@EmployeeUserId", SqlDbType.Int).Value = employeeId;

                employeeCommand.Parameters.Add(
                    "@OrganizationId", SqlDbType.Int).Value = organizationId;

                var exists = Convert.ToInt32(
                    await employeeCommand.ExecuteScalarAsync(cancellationToken));

                if (exists == 0)
                {
                    return NotFound(new
                    {
                        message = "Employee not found."
                    });
                }
            }

            await using var command = new SqlCommand(servicesSql, connection);

            command.Parameters.Add(
                "@EmployeeUserId", SqlDbType.Int).Value = employeeId;

            command.Parameters.Add(
                "@OrganizationId", SqlDbType.Int).Value = organizationId;

            var services = new List<object>();

            await using var reader =
                await command.ExecuteReaderAsync(cancellationToken);

            while (await reader.ReadAsync(cancellationToken))
            {
                services.Add(new
                {
                    employeeServiceId = reader.GetInt32(
                        reader.GetOrdinal("EmployeeServiceId")),

                    serviceId = reader.GetInt32(
                        reader.GetOrdinal("ServiceId")),

                    serviceName = reader.GetString(
                        reader.GetOrdinal("ServiceName")),

                    description = reader.IsDBNull(
                        reader.GetOrdinal("Description"))
                            ? null
                            : reader.GetString(
                                reader.GetOrdinal("Description")),

                    estimatedDuration = reader.GetInt32(
                        reader.GetOrdinal("EstimatedDuration")),

                    isActive = reader.GetBoolean(
                        reader.GetOrdinal("IsActive")),

                    assignedAt = reader.GetDateTime(
                        reader.GetOrdinal("AssignedAt"))
                });
            }

            return Ok(services);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error retrieving services for employee {EmployeeId}.",
                employeeId);

            return StatusCode(500, new
            {
                message = "An error occurred while retrieving employee services."
            });
        }
    }

    // POST: api/admin/employees/{employeeId}/services
    [HttpPost("employees/{employeeId:int}/services")]
    public async Task<IActionResult> AssignService(
        int employeeId,
        [FromBody] AssignEmployeeServiceRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetAdminContext(
            out int organizationId,
            out int adminUserId))
        {
            return Forbid();
        }

        // The INSERT only succeeds when all three records are valid:
        // active employee, active service, and active admin in this organization.
        const string insertSql = """
            INSERT INTO dbo.EmployeeServices
                (EmployeeUserId, ServiceId, OrganizationId, AssignedByUserId)
            OUTPUT
                INSERTED.EmployeeServiceId,
                INSERTED.AssignedAt
            SELECT
                @EmployeeUserId,
                @ServiceId,
                @OrganizationId,
                @AssignedByUserId
            WHERE EXISTS
            (
                SELECT 1
                FROM dbo.Users
                WHERE UserId = @EmployeeUserId
                  AND OrganizationId = @OrganizationId
                  AND Role = 'EMPLOYEE'
                  AND IsActive = 1
            )
            AND EXISTS
            (
                SELECT 1
                FROM dbo.Services
                WHERE ServiceId = @ServiceId
                  AND OrganizationId = @OrganizationId
                  AND IsActive = 1
            )
            AND EXISTS
            (
                SELECT 1
                FROM dbo.Users
                WHERE UserId = @AssignedByUserId
                  AND OrganizationId = @OrganizationId
                  AND Role = 'ADMIN'
                  AND IsActive = 1
            );
            """;

        const string validationSql = """
            SELECT
                CASE
                    WHEN NOT EXISTS
                    (
                        SELECT 1
                        FROM dbo.Users
                        WHERE UserId = @EmployeeUserId
                          AND OrganizationId = @OrganizationId
                          AND Role = 'EMPLOYEE'
                    ) THEN 1

                    WHEN EXISTS
                    (
                        SELECT 1
                        FROM dbo.Users
                        WHERE UserId = @EmployeeUserId
                          AND OrganizationId = @OrganizationId
                          AND Role = 'EMPLOYEE'
                          AND IsActive = 0
                    ) THEN 2

                    WHEN NOT EXISTS
                    (
                        SELECT 1
                        FROM dbo.Services
                        WHERE ServiceId = @ServiceId
                          AND OrganizationId = @OrganizationId
                    ) THEN 3

                    WHEN EXISTS
                    (
                        SELECT 1
                        FROM dbo.Services
                        WHERE ServiceId = @ServiceId
                          AND OrganizationId = @OrganizationId
                          AND IsActive = 0
                    ) THEN 4

                    WHEN NOT EXISTS
                    (
                        SELECT 1
                        FROM dbo.Users
                        WHERE UserId = @AssignedByUserId
                          AND OrganizationId = @OrganizationId
                          AND Role = 'ADMIN'
                          AND IsActive = 1
                    ) THEN 5

                    ELSE 0
                END;
            """;

        try
        {
            await using var connection =
                _dbConnectionFactory.CreateConnection();

            await connection.OpenAsync(cancellationToken);

            await using var command = new SqlCommand(insertSql, connection);

            command.Parameters.Add(
                "@EmployeeUserId", SqlDbType.Int).Value = employeeId;

            command.Parameters.Add(
                "@ServiceId", SqlDbType.Int).Value = request.ServiceId;

            command.Parameters.Add(
                "@OrganizationId", SqlDbType.Int).Value = organizationId;

            command.Parameters.Add(
                "@AssignedByUserId", SqlDbType.Int).Value = adminUserId;

            int employeeServiceId;
            DateTime assignedAt;

            try
            {
                await using var reader =
                    await command.ExecuteReaderAsync(cancellationToken);

                if (await reader.ReadAsync(cancellationToken))
                {
                    employeeServiceId = reader.GetInt32(0);
                    assignedAt = reader.GetDateTime(1);
                }
                else
                {
                    await reader.CloseAsync();

                    await using var validationCommand =
                        new SqlCommand(validationSql, connection);

                    validationCommand.Parameters.Add(
                        "@EmployeeUserId", SqlDbType.Int).Value = employeeId;

                    validationCommand.Parameters.Add(
                        "@ServiceId", SqlDbType.Int).Value = request.ServiceId;

                    validationCommand.Parameters.Add(
                        "@OrganizationId", SqlDbType.Int).Value = organizationId;

                    validationCommand.Parameters.Add(
                        "@AssignedByUserId", SqlDbType.Int).Value = adminUserId;

                    int validationResult = Convert.ToInt32(
                        await validationCommand.ExecuteScalarAsync(
                            cancellationToken));

                    return validationResult switch
                    {
                        1 => NotFound(new { message = "Employee not found in your organization." }),
                        2 => Conflict(new { message = "This employee is inactive." }),
                        3 => NotFound(new { message = "Service not found in your organization." }),
                        4 => Conflict(new { message = "This service is inactive." }),
                        _ => Forbid()
                    };
                }
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                return Conflict(new
                {
                    message = "This service is already assigned to this employee."
                });
            }

            return Created(
                $"/api/admin/employees/{employeeId}/services",
                new
                {
                    employeeServiceId,
                    employeeUserId = employeeId,
                    serviceId = request.ServiceId,
                    assignedAt,
                    message = "Service assigned to employee successfully."
                });
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error assigning service {ServiceId} to employee {EmployeeId}.",
                request.ServiceId,
                employeeId);

            return StatusCode(500, new
            {
                message = "An error occurred while assigning the service."
            });
        }
    }

    // DELETE: api/admin/employees/{employeeId}/services/{serviceId}
    [HttpDelete("employees/{employeeId:int}/services/{serviceId:int}")]
    public async Task<IActionResult> RemoveService(
        int employeeId,
        int serviceId,
        CancellationToken cancellationToken)
    {
        if (!TryGetAdminContext(out int organizationId, out _))
            return Forbid();

        const string sql = """
            DELETE FROM dbo.EmployeeServices
            WHERE EmployeeUserId = @EmployeeUserId
              AND ServiceId = @ServiceId
              AND OrganizationId = @OrganizationId;
            """;

        try
        {
            await using var connection =
                _dbConnectionFactory.CreateConnection();

            await connection.OpenAsync(cancellationToken);

            await using var command = new SqlCommand(sql, connection);

            command.Parameters.Add(
                "@EmployeeUserId", SqlDbType.Int).Value = employeeId;

            command.Parameters.Add(
                "@ServiceId", SqlDbType.Int).Value = serviceId;

            command.Parameters.Add(
                "@OrganizationId", SqlDbType.Int).Value = organizationId;

            int affectedRows =
                await command.ExecuteNonQueryAsync(cancellationToken);

            if (affectedRows == 0)
            {
                return NotFound(new
                {
                    message = "Employee-service assignment not found."
                });
            }

            return Ok(new
            {
                message = "Service assignment removed successfully."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error removing service {ServiceId} from employee {EmployeeId}.",
                serviceId,
                employeeId);

            return StatusCode(500, new
            {
                message = "An error occurred while removing the assignment."
            });
        }
    }

    private bool TryGetAdminContext(
        out int organizationId,
        out int adminUserId)
    {
        organizationId = 0;
        adminUserId = 0;

        var organizationClaim = User.FindFirst("organizationId")?.Value;
        var userIdClaim = User.FindFirst("sub")?.Value;

        return int.TryParse(organizationClaim, out organizationId)
            && organizationId > 0
            && int.TryParse(userIdClaim, out adminUserId)
            && adminUserId > 0;
    }
}
