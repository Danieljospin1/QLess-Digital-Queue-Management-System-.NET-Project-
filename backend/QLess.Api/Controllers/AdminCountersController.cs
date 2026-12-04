using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using QLess.Api.Data;
using QLess.Api.DTOs.Admin.Counters;
using System;
using System.Collections.Generic;
using System.Data;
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

        await using var transaction =
            (SqlTransaction)await connection.BeginTransactionAsync(
                cancellationToken);

        try
        {
            // The branch and service must both belong to this organization
            // and must both be active.
            bool branchAndServiceValid =
                await IsActiveBranchAndServiceAsync(
                    connection,
                    transaction,
                    request.BranchId,
                    request.ServiceId,
                    organizationId,
                    cancellationToken);

            if (!branchAndServiceValid)
            {
                await transaction.RollbackAsync(CancellationToken.None);

                return BadRequest(new
                {
                    message = "The selected branch or service does not exist, is inactive, or does not belong to your organization."
                });
            }

            // Lock the employee-service assignment so that another request
            // cannot remove it while this counter is being created.
            if (request.AssignedStaffId.HasValue)
            {
                bool staffValid = await IsValidAssignedStaffAsync(
                    connection,
                    transaction,
                    request.AssignedStaffId.Value,
                    request.BranchId,
                    request.ServiceId,
                    organizationId,
                    cancellationToken);

                if (!staffValid)
                {
                    await transaction.RollbackAsync(
                        CancellationToken.None);

                    return BadRequest(new
                    {
                        message = "The selected employee must be active, belong to the selected branch, and be assigned to the selected service."
                    });
                }

                bool alreadyAssigned =
    await IsAssignedToAnotherCounterAsync(
        connection,
        transaction,
        request.AssignedStaffId.Value,
        null,
        cancellationToken);

                if (alreadyAssigned)
                {
                    await transaction.RollbackAsync(
                        CancellationToken.None);

                    return Conflict(new
                    {
                        message = "This employee is already assigned to another counter."
                    });
                }
            }

            const string sql = """
                INSERT INTO dbo.Counters
                (
                    CounterName,
                    CounterNumber,
                    ServiceId,
                    BranchId,
                    AssignedStaffId
                )
                OUTPUT INSERTED.CounterId
                VALUES
                (
                    @CounterName,
                    @CounterNumber,
                    @ServiceId,
                    @BranchId,
                    @AssignedStaffId
                );
                """;

            await using var command = new SqlCommand(
                sql,
                connection,
                transaction);

            command.Parameters.Add(
                "@CounterName",
                SqlDbType.NVarChar,
                100).Value = request.CounterName.Trim();

            command.Parameters.Add(
                "@CounterNumber",
                SqlDbType.Int).Value = request.CounterNumber;

            command.Parameters.Add(
                "@ServiceId",
                SqlDbType.Int).Value = request.ServiceId;

            command.Parameters.Add(
                "@BranchId",
                SqlDbType.Int).Value = request.BranchId;

            command.Parameters.Add(
                "@AssignedStaffId",
                SqlDbType.Int).Value =
                    request.AssignedStaffId.HasValue
                        ? request.AssignedStaffId.Value
                        : DBNull.Value;

            int counterId = Convert.ToInt32(
                await command.ExecuteScalarAsync(cancellationToken));

            await transaction.CommitAsync(cancellationToken);

            return CreatedAtAction(
                nameof(GetCounter),
                new { id = counterId },
                new
                {
                    counterId,
                    branchId = request.BranchId,
                    message = "Counter created successfully."
                });
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            await transaction.RollbackAsync(
                CancellationToken.None);

            if (ex.Message.Contains(
                "UX_Counters_AssignedStaffId",
                StringComparison.OrdinalIgnoreCase))
            {
                return Conflict(new
                {
                    message = "This employee is already assigned to another counter."
                });
            }

            return Conflict(new
            {
                message = "This counter number already exists for the selected service."
            });
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(CancellationToken.None);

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
                c.BranchId,
                b.BranchName,
                c.AssignedStaffId,
                u.FullName AS AssignedStaffName,
                c.IsActive
            FROM dbo.Counters c
            INNER JOIN dbo.Services s
                ON s.ServiceId = c.ServiceId
            INNER JOIN dbo.Branches b
                ON b.BranchId = c.BranchId
               AND b.OrganizationId = s.OrganizationId
            LEFT JOIN dbo.Users u
                ON u.UserId = c.AssignedStaffId
            WHERE s.OrganizationId = @OrganizationId
            ORDER BY
                b.BranchName,
                s.ServiceName,
                c.CounterNumber;
            """;

        try
        {
            await using var connection =
                _dbConnectionFactory.CreateConnection();

            await connection.OpenAsync(cancellationToken);

            await using var command = new SqlCommand(sql, connection);

            command.Parameters.Add(
                "@OrganizationId",
                SqlDbType.Int).Value = organizationId;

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
                c.BranchId,
                b.BranchName,
                c.AssignedStaffId,
                u.FullName AS AssignedStaffName,
                c.IsActive
            FROM dbo.Counters c
            INNER JOIN dbo.Services s
                ON s.ServiceId = c.ServiceId
            INNER JOIN dbo.Branches b
                ON b.BranchId = c.BranchId
               AND b.OrganizationId = s.OrganizationId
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
                "@CounterId",
                SqlDbType.Int).Value = id;

            command.Parameters.Add(
                "@OrganizationId",
                SqlDbType.Int).Value = organizationId;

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
            _logger.LogError(
                ex,
                "Error retrieving counter {CounterId}.",
                id);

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

        await using var transaction =
            (SqlTransaction)await connection.BeginTransactionAsync(
                cancellationToken);

        try
        {
            // Lock the counter and retrieve its existing branch and service.
            const string getCounterSql = """
                SELECT
                    c.BranchId,
                    c.ServiceId
                FROM dbo.Counters c WITH (UPDLOCK, HOLDLOCK)
                INNER JOIN dbo.Services s
                    ON s.ServiceId = c.ServiceId
                WHERE c.CounterId = @CounterId
                  AND s.OrganizationId = @OrganizationId;
                """;

            int branchId;
            int serviceId;

            await using (var getCommand = new SqlCommand(
                getCounterSql,
                connection,
                transaction))
            {
                getCommand.Parameters.Add(
                    "@CounterId",
                    SqlDbType.Int).Value = id;

                getCommand.Parameters.Add(
                    "@OrganizationId",
                    SqlDbType.Int).Value = organizationId;

                await using var reader =
                    await getCommand.ExecuteReaderAsync(cancellationToken);

                if (!await reader.ReadAsync(cancellationToken))
                {
                    await reader.DisposeAsync();
                    await transaction.RollbackAsync(
                        CancellationToken.None);

                    return NotFound(new
                    {
                        message = "Counter not found."
                    });
                }

                branchId = reader.GetInt32(
                    reader.GetOrdinal("BranchId"));

                serviceId = reader.GetInt32(
                    reader.GetOrdinal("ServiceId"));
            }

            bool branchAndServiceValid =
                await IsActiveBranchAndServiceAsync(
                    connection,
                    transaction,
                    branchId,
                    serviceId,
                    organizationId,
                    cancellationToken);

            if (!branchAndServiceValid)
            {
                await transaction.RollbackAsync(CancellationToken.None);

                return Conflict(new
                {
                    message = "This counter belongs to an inactive branch or service and cannot be updated."
                });
            }

            if (request.AssignedStaffId.HasValue)
            {
                bool staffValid = await IsValidAssignedStaffAsync(
                    connection,
                    transaction,
                    request.AssignedStaffId.Value,
                    branchId,
                    serviceId,
                    organizationId,
                    cancellationToken);

                if (!staffValid)
                {
                    await transaction.RollbackAsync(
                        CancellationToken.None);

                    return BadRequest(new
                    {
                        message = "The selected employee must be active, belong to this counter's branch, and be assigned to its service."
                    });
                }

                bool alreadyAssigned =
    await IsAssignedToAnotherCounterAsync(
        connection,
        transaction,
        request.AssignedStaffId.Value,
        id,
        cancellationToken);

                if (alreadyAssigned)
                {
                    await transaction.RollbackAsync(
                        CancellationToken.None);

                    return Conflict(new
                    {
                        message = "This employee is already assigned to another counter."
                    });
                }
            }

            const string updateSql = """
                UPDATE c
                SET
                    c.CounterName = @CounterName,
                    c.CounterNumber = @CounterNumber,
                    c.AssignedStaffId = @AssignedStaffId
                FROM dbo.Counters c
                INNER JOIN dbo.Services s
                    ON s.ServiceId = c.ServiceId
                WHERE c.CounterId = @CounterId
                  AND s.OrganizationId = @OrganizationId;
                """;

            await using var command = new SqlCommand(
                updateSql,
                connection,
                transaction);

            command.Parameters.Add(
                "@CounterName",
                SqlDbType.NVarChar,
                100).Value = request.CounterName.Trim();

            command.Parameters.Add(
                "@CounterNumber",
                SqlDbType.Int).Value = request.CounterNumber;

            command.Parameters.Add(
                "@AssignedStaffId",
                SqlDbType.Int).Value =
                    request.AssignedStaffId.HasValue
                        ? request.AssignedStaffId.Value
                        : DBNull.Value;

            command.Parameters.Add(
                "@CounterId",
                SqlDbType.Int).Value = id;

            command.Parameters.Add(
                "@OrganizationId",
                SqlDbType.Int).Value = organizationId;

            await command.ExecuteNonQueryAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            return Ok(new
            {
                message = "Counter updated successfully."
            });
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            await transaction.RollbackAsync(CancellationToken.None);

            return Conflict(new
            {
                message = "This counter number already exists for the service."
            });
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(CancellationToken.None);

            _logger.LogError(
                ex,
                "Error updating counter {CounterId}.",
                id);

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

        await using var connection =
            _dbConnectionFactory.CreateConnection();

        await connection.OpenAsync(cancellationToken);

        await using var transaction =
            (SqlTransaction)await connection.BeginTransactionAsync(
                cancellationToken);

        try
        {
            int branchId;
            int serviceId;
            int? assignedStaffId;

            const string getCounterSql = """
                SELECT
                    c.BranchId,
                    c.ServiceId,
                    c.AssignedStaffId
                FROM dbo.Counters c WITH (UPDLOCK, HOLDLOCK)
                INNER JOIN dbo.Services s
                    ON s.ServiceId = c.ServiceId
                WHERE c.CounterId = @CounterId
                  AND s.OrganizationId = @OrganizationId;
                """;

            await using (var command = new SqlCommand(
                getCounterSql,
                connection,
                transaction))
            {
                command.Parameters.Add(
                    "@CounterId",
                    SqlDbType.Int).Value = id;

                command.Parameters.Add(
                    "@OrganizationId",
                    SqlDbType.Int).Value = organizationId;

                await using var reader =
                    await command.ExecuteReaderAsync(cancellationToken);

                if (!await reader.ReadAsync(cancellationToken))
                {
                    await reader.DisposeAsync();
                    await transaction.RollbackAsync(
                        CancellationToken.None);

                    return NotFound(new
                    {
                        message = "Counter not found."
                    });
                }

                branchId = reader.GetInt32(
                    reader.GetOrdinal("BranchId"));

                serviceId = reader.GetInt32(
                    reader.GetOrdinal("ServiceId"));

                int staffOrdinal =
                    reader.GetOrdinal("AssignedStaffId");

                assignedStaffId = reader.IsDBNull(staffOrdinal)
                    ? null
                    : reader.GetInt32(staffOrdinal);
            }

            // Deactivation is always allowed. Activation requires all
            // related records to be valid and active.
            if (request.IsActive)
            {
                bool branchAndServiceValid =
                    await IsActiveBranchAndServiceAsync(
                        connection,
                        transaction,
                        branchId,
                        serviceId,
                        organizationId,
                        cancellationToken);

                if (!branchAndServiceValid)
                {
                    await transaction.RollbackAsync(
                        CancellationToken.None);

                    return Conflict(new
                    {
                        message = "The counter cannot be activated because its branch or service is inactive."
                    });
                }

                if (assignedStaffId.HasValue)
                {
                    bool staffValid = await IsValidAssignedStaffAsync(
                        connection,
                        transaction,
                        assignedStaffId.Value,
                        branchId,
                        serviceId,
                        organizationId,
                        cancellationToken);

                    if (!staffValid)
                    {
                        await transaction.RollbackAsync(
                            CancellationToken.None);

                        return Conflict(new
                        {
                            message = "The counter cannot be activated because its assigned employee is inactive, belongs to another branch, or is not assigned to this service."
                        });
                    }
                }
            }

            const string updateSql = """
                UPDATE c
                SET c.IsActive = @IsActive
                FROM dbo.Counters c
                INNER JOIN dbo.Services s
                    ON s.ServiceId = c.ServiceId
                WHERE c.CounterId = @CounterId
                  AND s.OrganizationId = @OrganizationId;
                """;

            await using var updateCommand = new SqlCommand(
                updateSql,
                connection,
                transaction);

            updateCommand.Parameters.Add(
                "@IsActive",
                SqlDbType.Bit).Value = request.IsActive;

            updateCommand.Parameters.Add(
                "@CounterId",
                SqlDbType.Int).Value = id;

            updateCommand.Parameters.Add(
                "@OrganizationId",
                SqlDbType.Int).Value = organizationId;

            await updateCommand.ExecuteNonQueryAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);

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
            await transaction.RollbackAsync(CancellationToken.None);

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
    // Prefer deactivation. This endpoint is retained for compatibility.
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
                "@CounterId",
                SqlDbType.Int).Value = id;

            command.Parameters.Add(
                "@OrganizationId",
                SqlDbType.Int).Value = organizationId;

            var result = await command.ExecuteScalarAsync(
                cancellationToken);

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
                message = "This counter cannot be deleted because it is referenced by existing queues or tickets. Deactivate it instead."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error deleting counter {CounterId}.",
                id);

            return StatusCode(500, new
            {
                message = "An error occurred while deleting the counter."
            });
        }
    }

    // Checks that both the branch and service are active and belong
    // to the administrator's organization.
    private static async Task<bool> IsActiveBranchAndServiceAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        int branchId,
        int serviceId,
        int organizationId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT COUNT(1)
            FROM dbo.Branches b WITH (UPDLOCK, HOLDLOCK)
            INNER JOIN dbo.Services s WITH (UPDLOCK, HOLDLOCK)
                ON s.OrganizationId = b.OrganizationId
            WHERE b.BranchId = @BranchId
              AND b.OrganizationId = @OrganizationId
              AND b.IsActive = 1
              AND s.ServiceId = @ServiceId
              AND s.IsActive = 1;
            """;

        await using var command = new SqlCommand(
            sql,
            connection,
            transaction);

        command.Parameters.Add(
            "@BranchId",
            SqlDbType.Int).Value = branchId;

        command.Parameters.Add(
            "@ServiceId",
            SqlDbType.Int).Value = serviceId;

        command.Parameters.Add(
            "@OrganizationId",
            SqlDbType.Int).Value = organizationId;

        return Convert.ToInt32(
            await command.ExecuteScalarAsync(cancellationToken)) > 0;
    }

    // The EmployeeServices row is locked with UPDLOCK and HOLDLOCK.
    // This coordinates with the employee-service removal endpoint,
    // which must acquire the same lock before deleting the assignment.
    private static async Task<bool> IsValidAssignedStaffAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        int employeeId,
        int branchId,
        int serviceId,
        int organizationId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT TOP (1) es.EmployeeUserId
            FROM dbo.EmployeeServices es WITH (UPDLOCK, HOLDLOCK)
            INNER JOIN dbo.Users u WITH (UPDLOCK, HOLDLOCK)
                ON u.UserId = es.EmployeeUserId
               AND u.OrganizationId = es.OrganizationId
               AND u.BranchId = es.BranchId
            WHERE es.EmployeeUserId = @EmployeeId
              AND es.OrganizationId = @OrganizationId
              AND es.BranchId = @BranchId
              AND es.ServiceId = @ServiceId
              AND u.Role = 'EMPLOYEE'
              AND u.IsActive = 1;
            """;

        await using var command = new SqlCommand(
            sql,
            connection,
            transaction);

        command.Parameters.Add(
            "@EmployeeId",
            SqlDbType.Int).Value = employeeId;

        command.Parameters.Add(
            "@OrganizationId",
            SqlDbType.Int).Value = organizationId;

        command.Parameters.Add(
            "@BranchId",
            SqlDbType.Int).Value = branchId;

        command.Parameters.Add(
            "@ServiceId",
            SqlDbType.Int).Value = serviceId;

        var result = await command.ExecuteScalarAsync(cancellationToken);

        return result is not null && result != DBNull.Value;
    }

    private bool TryGetOrganizationId(out int organizationId)
    {
        var claim = User.FindFirst("organizationId")?.Value;

        return int.TryParse(claim, out organizationId)
            && organizationId > 0;
    }

    private static CounterResponse MapCounter(SqlDataReader reader)
    {
        int staffIdOrdinal =
            reader.GetOrdinal("AssignedStaffId");

        int staffNameOrdinal =
            reader.GetOrdinal("AssignedStaffName");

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

            BranchId = reader.GetInt32(
                reader.GetOrdinal("BranchId")),

            BranchName = reader.GetString(
                reader.GetOrdinal("BranchName")),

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
    private static async Task<bool> IsAssignedToAnotherCounterAsync(
    SqlConnection connection,
    SqlTransaction transaction,
    int employeeId,
    int? currentCounterId,
    CancellationToken cancellationToken)
    {
        const string sql = """
        SELECT TOP (1) CounterId
        FROM dbo.Counters WITH (UPDLOCK, HOLDLOCK)
        WHERE AssignedStaffId = @EmployeeId
          AND (
              @CurrentCounterId IS NULL
              OR CounterId <> @CurrentCounterId
          );
        """;

        await using var command = new SqlCommand(
            sql,
            connection,
            transaction);

        command.Parameters.Add(
            "@EmployeeId",
            SqlDbType.Int).Value = employeeId;

        command.Parameters.Add(
            "@CurrentCounterId",
            SqlDbType.Int).Value =
                currentCounterId.HasValue
                    ? currentCounterId.Value
                    : DBNull.Value;

        var result = await command.ExecuteScalarAsync(
            cancellationToken);

        return result is not null && result != DBNull.Value;
    }
}