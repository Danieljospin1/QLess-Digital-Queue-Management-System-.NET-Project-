
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using QLess.Api.Data;
using QLess.Api.DTOs.Employee;
using System;
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Claims;

namespace QLess.Api.Controllers;

[ApiController]
[Authorize(Roles = "EMPLOYEE")]
[Route("api/employee")]
public class EmployeeDashboardController : ControllerBase
{
    private readonly DbConnectionFactory _dbConnectionFactory;
    private readonly ILogger<EmployeeDashboardController> _logger;

    public EmployeeDashboardController(
        DbConnectionFactory dbConnectionFactory,
        ILogger<EmployeeDashboardController> logger)
    {
        _dbConnectionFactory = dbConnectionFactory;
        _logger = logger;
    }

    // GET: api/employee/dashboard
    [HttpGet("dashboard")]
    public async Task<IActionResult> GetDashboard(
        CancellationToken cancellationToken)
    {
        // The employee ID comes from the authenticated JWT.
        if (!int.TryParse(
     User.FindFirstValue(ClaimTypes.NameIdentifier),
     out int employeeId))
        {
            _logger.LogWarning(
                "Employee dashboard request has no valid employee ID claim.");

            return Forbid();
        }

        const string sql = """
            SELECT
                u.UserId,
                u.FullName,
                u.Email,
                u.PhoneNumber,

                b.BranchId,
                b.BranchName,
                b.IsActive AS BranchIsActive,

                c.CounterId,
                c.CounterName,
                c.CounterNumber,
                c.IsActive AS CounterIsActive,

                s.ServiceId,
                s.ServiceName,
                s.IsActive AS ServiceIsActive

            FROM dbo.Users u

            INNER JOIN dbo.Branches b
                ON b.BranchId = u.BranchId
               AND b.OrganizationId = u.OrganizationId

            LEFT JOIN dbo.Counters c
             ON c.AssignedStaffId = u.UserId
            AND c.BranchId = u.BranchId

            LEFT JOIN dbo.Services s
                ON s.ServiceId = c.ServiceId
               AND s.OrganizationId = u.OrganizationId

            WHERE u.UserId = @EmployeeId
              AND u.Role = 'EMPLOYEE'
              AND u.IsActive = 1;
            """;

        try
        {
            await using var connection =
                _dbConnectionFactory.CreateConnection();

            await connection.OpenAsync(cancellationToken);

            await using var command =
                new SqlCommand(sql, connection);

            command.Parameters.Add(
                "@EmployeeId",
                SqlDbType.Int).Value = employeeId;

            await using var reader =
                await command.ExecuteReaderAsync(cancellationToken);

            if (!await reader.ReadAsync(cancellationToken))
            {
                return Forbid();
            }

            int counterIdOrdinal =
                reader.GetOrdinal("CounterId");

            int counterNameOrdinal =
                reader.GetOrdinal("CounterName");

            int counterNumberOrdinal =
                reader.GetOrdinal("CounterNumber");

            int counterActiveOrdinal =
                reader.GetOrdinal("CounterIsActive");

            int serviceIdOrdinal =
                reader.GetOrdinal("ServiceId");

            int serviceNameOrdinal =
                reader.GetOrdinal("ServiceName");

            int serviceActiveOrdinal =
                reader.GetOrdinal("ServiceIsActive");

            var response = new EmployeeDashboardResponse
            {
                UserId = reader.GetInt32(
                    reader.GetOrdinal("UserId")),

                FullName = reader.GetString(
                    reader.GetOrdinal("FullName")),

                Email = reader.GetString(
                    reader.GetOrdinal("Email")),

                PhoneNumber = reader.IsDBNull(
                    reader.GetOrdinal("PhoneNumber"))
                        ? null
                        : reader.GetString(
                            reader.GetOrdinal("PhoneNumber")),

                BranchId = reader.GetInt32(
                    reader.GetOrdinal("BranchId")),

                BranchName = reader.GetString(
                    reader.GetOrdinal("BranchName")),

                BranchIsActive = reader.GetBoolean(
                    reader.GetOrdinal("BranchIsActive")),

                CounterId = reader.IsDBNull(counterIdOrdinal)
                    ? null
                    : reader.GetInt32(counterIdOrdinal),

                CounterName = reader.IsDBNull(counterNameOrdinal)
                    ? null
                    : reader.GetString(counterNameOrdinal),

                CounterNumber = reader.IsDBNull(counterNumberOrdinal)
                    ? null
                    : reader.GetInt32(counterNumberOrdinal),

                CounterIsActive = reader.IsDBNull(counterActiveOrdinal)
                    ? null
                    : reader.GetBoolean(counterActiveOrdinal),

                ServiceId = reader.IsDBNull(serviceIdOrdinal)
                    ? null
                    : reader.GetInt32(serviceIdOrdinal),

                ServiceName = reader.IsDBNull(serviceNameOrdinal)
                    ? null
                    : reader.GetString(serviceNameOrdinal),

                ServiceIsActive = reader.IsDBNull(serviceActiveOrdinal)
                    ? null
                    : reader.GetBoolean(serviceActiveOrdinal)
            };

            return Ok(response);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error retrieving dashboard for employee {EmployeeId}.",
                employeeId);

            return StatusCode(500, new
            {
                message = "An error occurred while retrieving the employee dashboard."
            });
        }
    }
}
