
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using QLess.Api.Data;
using QLess.Api.DTOs.Admin.Counters;
using System;
using System.Collections.Generic;
using System.Data;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;

namespace QLess.Api.Controllers;

[ApiController]
[Authorize(Roles = "ADMIN")]
[Route("api/admin/counters")]
public class AdminCountersController : ControllerBase
{
    private readonly DbConnectionFactory _dbConnectionFactory;
    private readonly ILogger<AdminCountersController> _logger;

    public AdminCountersController(
        DbConnectionFactory dbConnectionFactory,
        ILogger<AdminCountersController> logger)
    {
        _dbConnectionFactory = dbConnectionFactory;
        _logger = logger;
    }

    // POST: api/admin/counters
    [HttpPost]
    public async Task<IActionResult> CreateCounter(
        [FromBody] CounterRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetOrganizationId(out int organizationId))
            return Forbid();

        await using var connection =
            _dbConnectionFactory.CreateConnection();

        await connection.OpenAsync(cancellationToken);

        try
        {
            var serviceExists = await IsActiveServiceAsync(
                connection,
                request.ServiceId,
                organizationId,
                cancellationToken);

            if (!serviceExists)
            {
                return BadRequest(new
                {
                    message = "The selected service does not exist, is inactive, or does not belong to your organization."
                });
            }

            if (request.AssignedStaffId.HasValue)
            {
                var staffValid = await IsValidAssignedStaffAsync(
                    connection,
                    request.AssignedStaffId.Value,
                    request.ServiceId,
                    organizationId,
                    cancellationToken);

                if (!staffValid)
                {
                    return BadRequest(new
                    {
                        message = "The selected employee is not an active employee assigned to this service."
                    });
                }
            }

            const string sql = """
                INSERT INTO dbo.Counters
                    (CounterName, CounterNumber, ServiceId, AssignedStaffId)
                OUTPUT INSERTED.CounterId
                VALUES
                    (@CounterName, @CounterNumber, @ServiceId, @AssignedStaffId);
                """;

            await using var command = new SqlCommand(sql, connection);

            command.Parameters.Add(
                "@CounterName", SqlDbType.NVarChar, 100).Value =
                request.CounterName.Trim();

            command.Parameters.Add(
                "@CounterNumber", SqlDbType.Int).Value =
                request.CounterNumber;

            command.Parameters.Add(
                "@ServiceId", SqlDbType.Int).Value =
                request.ServiceId;

            command.Parameters.Add(
                "@AssignedStaffId", SqlDbType.Int).Value =
                request.AssignedStaffId.HasValue
                    ? request.AssignedStaffId.Value
                    : DBNull.Value;

            int counterId = Convert.ToInt32(
                await command.ExecuteScalarAsync(cancellationToken));

            return CreatedAtAction(
                nameof(GetCounter),
                new { id = counterId },
                new
                {
                    counterId,
                    message = "Counter created successfully."
                });
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            return Conflict(new
            {
                message = "This counter number already exists for the selected service."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating counter.");

            return StatusCode(500, new
            {
                message = "An unexpected error occurred while creating the counter."
            });
        }
    }

    // GET: api/admin/counters
    [HttpGet]
    public async Task<IActionResult> GetCounters(
        CancellationToken cancellationToken)
    {
        if (!TryGetOrganizationId(out int organizationId))
            return Forbid();

        const string sql = """
            SELECT
                c.CounterId,
                c.CounterName,
                c.CounterNumber,
                c.ServiceId,
                s.ServiceName,
                c.AssignedStaffId,
                u.FullName AS AssignedStaffName,
                c.IsActive
            FROM dbo.Counters c
            INNER JOIN dbo.Services s
                ON s.ServiceId = c.ServiceId
            LEFT JOIN dbo.Users u
                ON u.UserId = c.AssignedStaffId
            WHERE s.OrganizationId = @OrganizationId
            ORDER BY s.ServiceName, c.CounterNumber;
            """;

        try
        {
            await using var connection =
                _dbConnectionFactory.CreateConnection();

            await connection.OpenAsync(cancellationToken);

            await using var command = new SqlCommand(sql, connection);

            command.Parameters.Add(
                "@OrganizationId", SqlDbType.Int).Value = organizationId;

            var counters = new List<CounterResponse>();

            await using var reader =
                await command.ExecuteReaderAsync(cancellationToken);

            while (await reader.ReadAsync(cancellationToken))
            {
                counters.Add(MapCounter(reader));
            }

            return Ok(counters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving counters.");

            return StatusCode(500, new
            {
                message = "An error occurred while retrieving counters."
            });
        }
    }

    // GET: api/admin/counters/{id}
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetCounter(
        int id,
        CancellationToken cancellationToken)
    {
        if (!TryGetOrganizationId(out int organizationId))
            return Forbid();

        const string sql = """
            SELECT
                c.CounterId,
                c.CounterName,
                c.CounterNumber,
                c.ServiceId,
                s.ServiceName,
                c.AssignedStaffId,
                u.FullName AS AssignedStaffName,
                c.IsActive
            FROM dbo.Counters c
            INNER JOIN dbo.Services s
                ON s.ServiceId = c.ServiceId
            LEFT JOIN dbo.Users u
                ON u.UserId = c.AssignedStaffId
            WHERE c.CounterId = @CounterId
              AND s.OrganizationId = @OrganizationId;
            """;

        try
        {
            await using var connection =
                _dbConnectionFactory.CreateConnection();

            await connection.OpenAsync(cancellationToken);

            await using var command = new SqlCommand(sql, connection);

            command.Parameters.Add(
                "@CounterId", SqlDbType.Int).Value = id;

            command.Parameters.Add(
                "@OrganizationId", SqlDbType.Int).Value = organizationId;

            await using var reader =
                await command.ExecuteReaderAsync(cancellationToken);

            if (!await reader.ReadAsync(cancellationToken))
            {
                return NotFound(new
                {
                    message = "Counter not found."
                });
            }

            return Ok(MapCounter(reader));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving counter {CounterId}.", id);

            return StatusCode(500, new
            {
                message = "An error occurred while retrieving the counter."
            });
        }
    }

    // PUT: api/admin/counters/{id}
    [HttpPut("{id:int}")]
    public async Task<IActionResult> UpdateCounter(
        int id,
        [FromBody] UpdateCounterRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetOrganizationId(out int organizationId))
            return Forbid();

        await using var connection =
            _dbConnectionFactory.CreateConnection();

        await connection.OpenAsync(cancellationToken);

        try
        {
            // Get the counter's existing service.
            const string getServiceSql = """
                SELECT c.ServiceId
                FROM dbo.Counters c
                INNER JOIN dbo.Services s
                    ON s.ServiceId = c.ServiceId
                WHERE c.CounterId = @CounterId
                  AND s.OrganizationId = @OrganizationId;
                """;

            int serviceId;

            await using (var serviceCommand =
                new SqlCommand(getServiceSql, connection))
            {
                serviceCommand.Parameters.Add(
                    "@CounterId", SqlDbType.Int).Value = id;

                serviceCommand.Parameters.Add(
                    "@OrganizationId", SqlDbType.Int).Value = organizationId;

                var result = await serviceCommand.ExecuteScalarAsync(
                    cancellationToken);

                if (result is null || result == DBNull.Value)
                {
                    return NotFound(new
                    {
                        message = "Counter not found."
                    });
                }

                serviceId = Convert.ToInt32(result);
            }

            if (request.AssignedStaffId.HasValue)
            {
                var staffValid = await IsValidAssignedStaffAsync(
                    connection,
                    request.AssignedStaffId.Value,
                    serviceId,
                    organizationId,
                    cancellationToken);

                if (!staffValid)
                {
                    return BadRequest(new
                    {
                        message = "The selected employee is not an active employee assigned to this service."
                    });
                }
            }

            const string updateSql = """
                UPDATE dbo.Counters
                SET
                    CounterName = @CounterName,
                    CounterNumber = @CounterNumber,
                    AssignedStaffId = @AssignedStaffId
                WHERE CounterId = @CounterId;
                """;

            await using var command = new SqlCommand(updateSql, connection);

            command.Parameters.Add(
                "@CounterName", SqlDbType.NVarChar, 100).Value =
                request.CounterName.Trim();

            command.Parameters.Add(
                "@CounterNumber", SqlDbType.Int).Value =
                request.CounterNumber;

            command.Parameters.Add(
                "@AssignedStaffId", SqlDbType.Int).Value =
                request.AssignedStaffId.HasValue
                    ? request.AssignedStaffId.Value
                    : DBNull.Value;

            command.Parameters.Add(
                "@CounterId", SqlDbType.Int).Value = id;

            await command.ExecuteNonQueryAsync(cancellationToken);

            return Ok(new
            {
                message = "Counter updated successfully."
            });
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            return Conflict(new
            {
                message = "This counter number already exists for the service."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating counter {CounterId}.", id);

            return StatusCode(500, new
            {
                message = "An error occurred while updating the counter."
            });
        }
    }

    // PATCH: api/admin/counters/{id}/status
    [HttpPatch("{id:int}/status")]
    public async Task<IActionResult> UpdateCounterStatus(
        int id,
        [FromBody] UpdateCounterStatusRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetOrganizationId(out int organizationId))
            return Forbid();

        const string sql = """
            UPDATE c
            SET IsActive = @IsActive
            FROM dbo.Counters c
            INNER JOIN dbo.Services s
                ON s.ServiceId = c.ServiceId
            WHERE c.CounterId = @CounterId
              AND s.OrganizationId = @OrganizationId;
            """;

        try
        {
            await using var connection =
                _dbConnectionFactory.CreateConnection();

            await connection.OpenAsync(cancellationToken);

            await using var command = new SqlCommand(sql, connection);

            command.Parameters.Add(
                "@IsActive", SqlDbType.Bit).Value = request.IsActive;

            command.Parameters.Add(
                "@CounterId", SqlDbType.Int).Value = id;

            command.Parameters.Add(
                "@OrganizationId", SqlDbType.Int).Value = organizationId;

            int affectedRows =
                await command.ExecuteNonQueryAsync(cancellationToken);

            if (affectedRows == 0)
            {
                return NotFound(new
                {
                    message = "Counter not found."
                });
            }

            return Ok(new
            {
                message = request.IsActive
                    ? "Counter activated successfully."
                    : "Counter deactivated successfully.",
                isActive = request.IsActive
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error changing status for counter {CounterId}.",
                id);

            return StatusCode(500, new
            {
                message = "An error occurred while updating counter status."
            });
        }
    }

    // DELETE: api/admin/counters/{id}
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteCounter(
        int id,
        CancellationToken cancellationToken)
    {
        if (!TryGetOrganizationId(out int organizationId))
            return Forbid();

        const string sql = """
            DELETE c
            OUTPUT DELETED.CounterId
            FROM dbo.Counters c
            INNER JOIN dbo.Services s
                ON s.ServiceId = c.ServiceId
            WHERE c.CounterId = @CounterId
              AND s.OrganizationId = @OrganizationId;
            """;

        try
        {
            await using var connection =
                _dbConnectionFactory.CreateConnection();

            await connection.OpenAsync(cancellationToken);

            await using var command = new SqlCommand(sql, connection);

            command.Parameters.Add(
                "@CounterId", SqlDbType.Int).Value = id;

            command.Parameters.Add(
                "@OrganizationId", SqlDbType.Int).Value = organizationId;

            var result = await command.ExecuteScalarAsync(cancellationToken);

            if (result is null || result == DBNull.Value)
            {
                return NotFound(new
                {
                    message = "Counter not found."
                });
            }

            return Ok(new
            {
                message = "Counter deleted successfully."
            });
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            return Conflict(new
            {
                message = "This counter cannot be deleted because it is referenced by existing tickets. Deactivate it instead."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting counter {CounterId}.", id);

            return StatusCode(500, new
            {
                message = "An error occurred while deleting the counter."
            });
        }
    }

    private async Task<bool> IsActiveServiceAsync(
        SqlConnection connection,
        int serviceId,
        int organizationId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT COUNT(1)
            FROM dbo.Services
            WHERE ServiceId = @ServiceId
              AND OrganizationId = @OrganizationId
              AND IsActive = 1;
            """;

        await using var command = new SqlCommand(sql, connection);

        command.Parameters.Add(
            "@ServiceId", SqlDbType.Int).Value = serviceId;

        command.Parameters.Add(
            "@OrganizationId", SqlDbType.Int).Value = organizationId;

        return Convert.ToInt32(
            await command.ExecuteScalarAsync(cancellationToken)) > 0;
    }

    private async Task<bool> IsValidAssignedStaffAsync(
        SqlConnection connection,
        int employeeId,
        int serviceId,
        int organizationId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT COUNT(1)
            FROM dbo.Users u
            INNER JOIN dbo.EmployeeServices es
                ON es.EmployeeUserId = u.UserId
               AND es.OrganizationId = u.OrganizationId
            WHERE u.UserId = @EmployeeId
              AND u.OrganizationId = @OrganizationId
              AND u.Role = 'EMPLOYEE'
              AND u.IsActive = 1
              AND es.ServiceId = @ServiceId;
            """;

        await using var command = new SqlCommand(sql, connection);

        command.Parameters.Add(
            "@EmployeeId", SqlDbType.Int).Value = employeeId;

        command.Parameters.Add(
            "@ServiceId", SqlDbType.Int).Value = serviceId;

        command.Parameters.Add(
            "@OrganizationId", SqlDbType.Int).Value = organizationId;

        return Convert.ToInt32(
            await command.ExecuteScalarAsync(cancellationToken)) > 0;
    }

    private bool TryGetOrganizationId(out int organizationId)
    {
        var claim = User.FindFirst("organizationId")?.Value;

        return int.TryParse(claim, out organizationId)
            && organizationId > 0;
    }

    private static CounterResponse MapCounter(SqlDataReader reader)
    {
        int staffIdOrdinal = reader.GetOrdinal("AssignedStaffId");
        int staffNameOrdinal = reader.GetOrdinal("AssignedStaffName");

        return new CounterResponse
        {
            CounterId = reader.GetInt32(
                reader.GetOrdinal("CounterId")),

            CounterName = reader.GetString(
                reader.GetOrdinal("CounterName")),

            CounterNumber = reader.GetInt32(
                reader.GetOrdinal("CounterNumber")),

            ServiceId = reader.GetInt32(
                reader.GetOrdinal("ServiceId")),

            ServiceName = reader.GetString(
                reader.GetOrdinal("ServiceName")),

            AssignedStaffId = reader.IsDBNull(staffIdOrdinal)
                ? null
                : reader.GetInt32(staffIdOrdinal),

            AssignedStaffName = reader.IsDBNull(staffNameOrdinal)
                ? null
                : reader.GetString(staffNameOrdinal),

            IsActive = reader.GetBoolean(
                reader.GetOrdinal("IsActive"))
        };
    }
}
