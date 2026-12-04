
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using QLess.Api.Data;
using QLess.Api.DTOs.Admin.Services;
using System;
using System.Collections.Generic;
using System.Data;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;

namespace QLess.Api.Controllers;

[Authorize(Roles = "ADMIN")]
[ApiController]
[Route("api/admin/services")]
public class AdminServicesController : ControllerBase
{
    private readonly DbConnectionFactory _dbConnectionFactory;
    private readonly ILogger<AdminServicesController> _logger;

    public AdminServicesController(
        DbConnectionFactory dbConnectionFactory,
        ILogger<AdminServicesController> logger)
    {
        _dbConnectionFactory = dbConnectionFactory;
        _logger = logger;
    }

    // POST: api/admin/services
    [HttpPost]
    public async Task<IActionResult> CreateService(
        [FromBody] ServiceRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetOrganizationId(out int organizationId))
            return Forbid();

        if (string.IsNullOrWhiteSpace(request.ServiceName))
        {
            return BadRequest(new
            {
                message = "Service name cannot be empty."
            });
        }

        const string sql = """
            INSERT INTO dbo.Services
                (ServiceName, Description, EstimatedDuration, OrganizationId)
            OUTPUT INSERTED.ServiceId
            VALUES
                (@ServiceName, @Description, @EstimatedDuration, @OrganizationId);
            """;

        await using var connection =
            _dbConnectionFactory.CreateConnection();

        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(sql, connection);

        AddServiceParameters(command, request);
        command.Parameters.Add(
            "@OrganizationId", SqlDbType.Int).Value = organizationId;

        var result = await command.ExecuteScalarAsync(cancellationToken);
        var serviceId = Convert.ToInt32(result);

        return CreatedAtAction(
            nameof(GetService),
            new { id = serviceId },
            new
            {
                serviceId,
                message = "Service created successfully."
            });
    }

    // GET: api/admin/services
    [HttpGet]
    public async Task<IActionResult> GetServices(
        CancellationToken cancellationToken)
    {
        if (!TryGetOrganizationId(out int organizationId))
            return Forbid();

        const string sql = """
            SELECT
                ServiceId,
                ServiceName,
                Description,
                EstimatedDuration,
                IsActive,
                CreatedAt
            FROM dbo.Services
            WHERE OrganizationId = @OrganizationId
            ORDER BY CreatedAt DESC;
            """;

        await using var connection =
            _dbConnectionFactory.CreateConnection();

        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(sql, connection);

        command.Parameters.Add(
            "@OrganizationId", SqlDbType.Int).Value = organizationId;

        var services = new List<ServiceResponse>();

        await using var reader =
            await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            services.Add(MapService(reader));
        }

        return Ok(services);
    }

    // GET: api/admin/services/{id}
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetService(
        int id,
        CancellationToken cancellationToken)
    {
        if (!TryGetOrganizationId(out int organizationId))
            return Forbid();

        const string sql = """
            SELECT
                ServiceId,
                ServiceName,
                Description,
                EstimatedDuration,
                IsActive,
                CreatedAt
            FROM dbo.Services
            WHERE ServiceId = @ServiceId
              AND OrganizationId = @OrganizationId;
            """;

        await using var connection =
            _dbConnectionFactory.CreateConnection();

        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(sql, connection);

        command.Parameters.Add(
            "@ServiceId", SqlDbType.Int).Value = id;

        command.Parameters.Add(
            "@OrganizationId", SqlDbType.Int).Value = organizationId;

        await using var reader =
            await command.ExecuteReaderAsync(cancellationToken);

        if (!await reader.ReadAsync(cancellationToken))
        {
            return NotFound(new
            {
                message = "Service not found."
            });
        }

        return Ok(MapService(reader));
    }

    // PUT: api/admin/services/{id}
    [HttpPut("{id:int}")]
    public async Task<IActionResult> UpdateService(
        int id,
        [FromBody] ServiceRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetOrganizationId(out int organizationId))
            return Forbid();

        if (string.IsNullOrWhiteSpace(request.ServiceName))
        {
            return BadRequest(new
            {
                message = "Service name cannot be empty."
            });
        }

        const string sql = """
            UPDATE dbo.Services
            SET
                ServiceName = @ServiceName,
                Description = @Description,
                EstimatedDuration = @EstimatedDuration
            WHERE ServiceId = @ServiceId
              AND OrganizationId = @OrganizationId;
            """;

        await using var connection =
            _dbConnectionFactory.CreateConnection();

        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(sql, connection);

        AddServiceParameters(command, request);

        command.Parameters.Add(
            "@ServiceId", SqlDbType.Int).Value = id;

        command.Parameters.Add(
            "@OrganizationId", SqlDbType.Int).Value = organizationId;

        var affectedRows =
            await command.ExecuteNonQueryAsync(cancellationToken);

        if (affectedRows == 0)
        {
            return NotFound(new
            {
                message = "Service not found."
            });
        }

        return Ok(new
        {
            message = "Service updated successfully."
        });
    }


    // PATCH: api/admin/services/{id}/status
    [HttpPatch("{id:int}/status")]
    public async Task<IActionResult> UpdateServiceStatus(
        int id,
        [FromBody] UpdateServiceStatusRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetOrganizationId(out int organizationId))
            return Forbid();

        await using var connection =
            _dbConnectionFactory.CreateConnection();

        await connection.OpenAsync(cancellationToken);

        await using var transaction =
            (SqlTransaction)await connection.BeginTransactionAsync(
                cancellationToken);

        try
        {
            // Lock the service row while checking and changing its status.
            const string serviceSql = """
            SELECT ServiceId
            FROM dbo.Services WITH (UPDLOCK, HOLDLOCK)
            WHERE ServiceId = @ServiceId
              AND OrganizationId = @OrganizationId;
            """;

            await using (var command = new SqlCommand(
                serviceSql,
                connection,
                transaction))
            {
                command.Parameters.Add(
                    "@ServiceId",
                    SqlDbType.Int).Value = id;

                command.Parameters.Add(
                    "@OrganizationId",
                    SqlDbType.Int).Value = organizationId;

                var result = await command.ExecuteScalarAsync(
                    cancellationToken);

                if (result == null || result == DBNull.Value)
                {
                    await transaction.RollbackAsync(
                        CancellationToken.None);

                    return NotFound(new
                    {
                        message = "Service not found."
                    });
                }
            }

            // An active queue prevents service deactivation.
            if (!request.IsActive)
            {
                const string activeQueuesSql = """
                SELECT COUNT(1)
                FROM dbo.Queues
                WHERE ServiceId = @ServiceId
                  AND QueueStatus IN ('OPEN', 'PAUSED');
                """;

                await using var command = new SqlCommand(
                    activeQueuesSql,
                    connection,
                    transaction);

                command.Parameters.Add(
                    "@ServiceId",
                    SqlDbType.Int).Value = id;

                int activeQueueCount = Convert.ToInt32(
                    await command.ExecuteScalarAsync(cancellationToken));

                if (activeQueueCount > 0)
                {
                    await transaction.RollbackAsync(
                        CancellationToken.None);

                    return Conflict(new
                    {
                        message = "This service cannot be deactivated while it has open or paused queues. End those queues first."
                    });
                }
            }

            const string updateSql = """
            UPDATE dbo.Services
            SET IsActive = @IsActive
            WHERE ServiceId = @ServiceId
              AND OrganizationId = @OrganizationId;
            """;

            await using (var command = new SqlCommand(
                updateSql,
                connection,
                transaction))
            {
                command.Parameters.Add(
                    "@IsActive",
                    SqlDbType.Bit).Value = request.IsActive;

                command.Parameters.Add(
                    "@ServiceId",
                    SqlDbType.Int).Value = id;

                command.Parameters.Add(
                    "@OrganizationId",
                    SqlDbType.Int).Value = organizationId;

                await command.ExecuteNonQueryAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);

            return Ok(new
            {
                message = request.IsActive
                    ? "Service activated successfully."
                    : "Service deactivated successfully.",
                isActive = request.IsActive
            });
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(CancellationToken.None);

            _logger.LogError(
                ex,
                "Error changing status for service {ServiceId}.",
                id);

            return StatusCode(500, new
            {
                message = "An error occurred while updating service status."
            });
        }
    }


    // DELETE: api/admin/services/{id}
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteService(
        int id,
        CancellationToken cancellationToken)
    {
        if (!TryGetOrganizationId(out int organizationId))
            return Forbid();

        const string sql = """
            DELETE FROM dbo.Services
            OUTPUT DELETED.ServiceId
            WHERE ServiceId = @ServiceId
              AND OrganizationId = @OrganizationId;
            """;

        await using var connection =
            _dbConnectionFactory.CreateConnection();

        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(sql, connection);

        command.Parameters.Add(
            "@ServiceId", SqlDbType.Int).Value = id;

        command.Parameters.Add(
            "@OrganizationId", SqlDbType.Int).Value = organizationId;

        try
        {
            var result =
                await command.ExecuteScalarAsync(cancellationToken);

            if (result is null || result == DBNull.Value)
            {
                return NotFound(new
                {
                    message = "Service not found."
                });
            }

            return Ok(new
            {
                message = "Service deleted successfully."
            });
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            return Conflict(new
            {
                message = "This service cannot be deleted because it has associated queues or tickets. Deactivate it instead."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error deleting service {ServiceId} for organization {OrganizationId}",
                id,
                organizationId);

            return StatusCode(500, new
            {
                message = "An unexpected error occurred while deleting the service."
            });
        }
    }

    private bool TryGetOrganizationId(out int organizationId)
    {
        var claim = User.FindFirst("organizationId")?.Value;

        return int.TryParse(claim, out organizationId)
            && organizationId > 0;
    }

    private static void AddServiceParameters(
        SqlCommand command,
        ServiceRequest request)
    {
        command.Parameters.Add(
            "@ServiceName", SqlDbType.NVarChar, 150).Value =
            request.ServiceName.Trim();

        command.Parameters.Add(
            "@Description", SqlDbType.NVarChar, 500).Value =
            string.IsNullOrWhiteSpace(request.Description)
                ? DBNull.Value
                : request.Description.Trim();

        command.Parameters.Add(
            "@EstimatedDuration", SqlDbType.Int).Value =
            request.EstimatedDuration;
    }

    private static ServiceResponse MapService(SqlDataReader reader)
    {
        return new ServiceResponse
        {
            ServiceId = reader.GetInt32(
                reader.GetOrdinal("ServiceId")),

            ServiceName = reader.GetString(
                reader.GetOrdinal("ServiceName")),

            Description = reader.IsDBNull(
                reader.GetOrdinal("Description"))
                ? null
                : reader.GetString(reader.GetOrdinal("Description")),

            EstimatedDuration = reader.GetInt32(
                reader.GetOrdinal("EstimatedDuration")),

            IsActive = reader.GetBoolean(
                reader.GetOrdinal("IsActive")),

            CreatedAt = reader.GetDateTime(
                reader.GetOrdinal("CreatedAt"))
        };
    }
}
