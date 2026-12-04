
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using QLess.Api.Data;
using QLess.Api.DTOs.Admin.Branches;
using System;
using System.Collections.Generic;
using System.Data;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;

namespace QLess.Api.Controllers;

[Authorize(Roles = "ADMIN")]
[ApiController]
[Route("api/admin/branches")]
public class AdminBranchesController : ControllerBase
{
    private readonly DbConnectionFactory _dbConnectionFactory;
    private readonly ILogger<AdminBranchesController> _logger;

    public AdminBranchesController(
        DbConnectionFactory dbConnectionFactory,
        ILogger<AdminBranchesController> logger)
    {
        _dbConnectionFactory = dbConnectionFactory;
        _logger = logger;
    }

    // GET: api/admin/branches
    [HttpGet]
    public async Task<IActionResult> GetBranches(
        CancellationToken cancellationToken)
    {
        if (!TryGetOrganizationId(out int organizationId))
            return Forbid();

        const string sql = """
            SELECT
                b.BranchId,
                b.OrganizationId,
                b.BranchName,
                b.Address,
                b.PhoneNumber,
                b.IsActive,
                b.CreatedAt,

                (
                    SELECT COUNT(*)
                    FROM dbo.Users u
                    WHERE u.BranchId = b.BranchId
                      AND u.Role = 'EMPLOYEE'
                ) AS EmployeeCount,

                (
                    SELECT COUNT(*)
                    FROM dbo.Counters c
                    WHERE c.BranchId = b.BranchId
                ) AS CounterCount

            FROM dbo.Branches b
            WHERE b.OrganizationId = @OrganizationId
            ORDER BY b.BranchName;
            """;

        try
        {
            var branches = new List<BranchResponse>();

            await using var connection =
                _dbConnectionFactory.CreateConnection();

            await connection.OpenAsync(cancellationToken);

            await using var command = new SqlCommand(sql, connection);

            command.Parameters.Add(
                "@OrganizationId", SqlDbType.Int).Value = organizationId;

            await using var reader =
                await command.ExecuteReaderAsync(cancellationToken);

            while (await reader.ReadAsync(cancellationToken))
            {
                branches.Add(ReadBranch(reader));
            }

            return Ok(branches);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error retrieving branches for organization {OrganizationId}",
                organizationId);

            return StatusCode(500, new
            {
                message = "An unexpected error occurred while retrieving branches."
            });
        }
    }

    // GET: api/admin/branches/{branchId}
    [HttpGet("{branchId:int}")]
    public async Task<IActionResult> GetBranch(
        int branchId,
        CancellationToken cancellationToken)
    {
        if (!TryGetOrganizationId(out int organizationId))
            return Forbid();

        const string sql = """
            SELECT
                b.BranchId,
                b.OrganizationId,
                b.BranchName,
                b.Address,
                b.PhoneNumber,
                b.IsActive,
                b.CreatedAt,

                (
                    SELECT COUNT(*)
                    FROM dbo.Users u
                    WHERE u.BranchId = b.BranchId
                      AND u.Role = 'EMPLOYEE'
                ) AS EmployeeCount,

                (
                    SELECT COUNT(*)
                    FROM dbo.Counters c
                    WHERE c.BranchId = b.BranchId
                ) AS CounterCount

            FROM dbo.Branches b
            WHERE b.BranchId = @BranchId
              AND b.OrganizationId = @OrganizationId;
            """;

        try
        {
            await using var connection =
                _dbConnectionFactory.CreateConnection();

            await connection.OpenAsync(cancellationToken);

            await using var command = new SqlCommand(sql, connection);

            command.Parameters.Add(
                "@BranchId", SqlDbType.Int).Value = branchId;

            command.Parameters.Add(
                "@OrganizationId", SqlDbType.Int).Value = organizationId;

            await using var reader =
                await command.ExecuteReaderAsync(cancellationToken);

            if (!await reader.ReadAsync(cancellationToken))
            {
                return NotFound(new
                {
                    message = "Branch not found."
                });
            }

            return Ok(ReadBranch(reader));
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error retrieving branch {BranchId}",
                branchId);

            return StatusCode(500, new
            {
                message = "An unexpected error occurred while retrieving the branch."
            });
        }
    }

    // POST: api/admin/branches
    [HttpPost]
    public async Task<IActionResult> CreateBranch(
        [FromBody] CreateBranchRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetOrganizationId(out int organizationId))
            return Forbid();

        const string sql = """
            INSERT INTO dbo.Branches
            (
                OrganizationId,
                BranchName,
                Address,
                PhoneNumber,
                IsActive
            )
            OUTPUT
                INSERTED.BranchId,
                INSERTED.OrganizationId,
                INSERTED.BranchName,
                INSERTED.Address,
                INSERTED.PhoneNumber,
                INSERTED.IsActive,
                INSERTED.CreatedAt
            VALUES
            (
                @OrganizationId,
                @BranchName,
                @Address,
                @PhoneNumber,
                1
            );
            """;

        try
        {
            await using var connection =
                _dbConnectionFactory.CreateConnection();

            await connection.OpenAsync(cancellationToken);

            await using var command = new SqlCommand(sql, connection);

            command.Parameters.Add(
                "@OrganizationId", SqlDbType.Int).Value = organizationId;

            command.Parameters.Add(
                "@BranchName", SqlDbType.NVarChar, 150).Value =
                request.BranchName.Trim();

            command.Parameters.Add(
                "@Address", SqlDbType.NVarChar, 250).Value =
                string.IsNullOrWhiteSpace(request.Address)
                    ? DBNull.Value
                    : request.Address.Trim();

            command.Parameters.Add(
                "@PhoneNumber", SqlDbType.NVarChar, 20).Value =
                string.IsNullOrWhiteSpace(request.PhoneNumber)
                    ? DBNull.Value
                    : request.PhoneNumber.Trim();

            await using var reader =
                await command.ExecuteReaderAsync(cancellationToken);

            await reader.ReadAsync(cancellationToken);

            var response = new BranchResponse
            {
                BranchId = reader.GetInt32(
                    reader.GetOrdinal("BranchId")),

                OrganizationId = reader.GetInt32(
                    reader.GetOrdinal("OrganizationId")),

                BranchName = reader.GetString(
                    reader.GetOrdinal("BranchName")),

                Address = reader.IsDBNull(reader.GetOrdinal("Address"))
                    ? null
                    : reader.GetString(reader.GetOrdinal("Address")),

                PhoneNumber = reader.IsDBNull(
                    reader.GetOrdinal("PhoneNumber"))
                    ? null
                    : reader.GetString(reader.GetOrdinal("PhoneNumber")),

                IsActive = reader.GetBoolean(
                    reader.GetOrdinal("IsActive")),

                CreatedAt = reader.GetDateTime(
                    reader.GetOrdinal("CreatedAt")),

                EmployeeCount = 0,
                CounterCount = 0
            };

            return CreatedAtAction(
                nameof(GetBranch),
                new { branchId = response.BranchId },
                response);
        }
        catch (SqlException ex) when (
            ex.Number == 2601 || ex.Number == 2627)
        {
            return Conflict(new
            {
                message = "A branch with this name already exists in your organization."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error creating branch for organization {OrganizationId}",
                organizationId);

            return StatusCode(500, new
            {
                message = "An unexpected error occurred while creating the branch."
            });
        }
    }

    // PUT: api/admin/branches/{branchId}
    [HttpPut("{branchId:int}")]
    public async Task<IActionResult> UpdateBranch(
        int branchId,
        [FromBody] UpdateBranchRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetOrganizationId(out int organizationId))
            return Forbid();

        const string sql = """
            UPDATE dbo.Branches
            SET
                BranchName = @BranchName,
                Address = @Address,
                PhoneNumber = @PhoneNumber
            WHERE BranchId = @BranchId
              AND OrganizationId = @OrganizationId;

            SELECT @@ROWCOUNT;
            """;

        try
        {
            await using var connection =
                _dbConnectionFactory.CreateConnection();

            await connection.OpenAsync(cancellationToken);

            await using var command = new SqlCommand(sql, connection);

            command.Parameters.Add(
                "@BranchId", SqlDbType.Int).Value = branchId;

            command.Parameters.Add(
                "@OrganizationId", SqlDbType.Int).Value = organizationId;

            command.Parameters.Add(
                "@BranchName", SqlDbType.NVarChar, 150).Value =
                request.BranchName.Trim();

            command.Parameters.Add(
                "@Address", SqlDbType.NVarChar, 250).Value =
                string.IsNullOrWhiteSpace(request.Address)
                    ? DBNull.Value
                    : request.Address.Trim();

            command.Parameters.Add(
                "@PhoneNumber", SqlDbType.NVarChar, 20).Value =
                string.IsNullOrWhiteSpace(request.PhoneNumber)
                    ? DBNull.Value
                    : request.PhoneNumber.Trim();

            int affectedRows = Convert.ToInt32(
                await command.ExecuteScalarAsync(cancellationToken));

            if (affectedRows == 0)
            {
                return NotFound(new
                {
                    message = "Branch not found."
                });
            }

            return Ok(new
            {
                message = "Branch updated successfully."
            });
        }
        catch (SqlException ex) when (
            ex.Number == 2601 || ex.Number == 2627)
        {
            return Conflict(new
            {
                message = "A branch with this name already exists in your organization."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error updating branch {BranchId}",
                branchId);

            return StatusCode(500, new
            {
                message = "An unexpected error occurred while updating the branch."
            });
        }
    }

    // PATCH: api/admin/branches/{branchId}/status
    [HttpPatch("{branchId:int}/status")]
    public async Task<IActionResult> UpdateBranchStatus(
        int branchId,
        [FromBody] UpdateBranchStatusRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetOrganizationId(out int organizationId))
            return Forbid();

        const string sql = """
            IF NOT EXISTS
            (
                SELECT 1
                FROM dbo.Branches
                WHERE BranchId = @BranchId
                  AND OrganizationId = @OrganizationId
            )
            BEGIN
                SELECT 0 AS Result;
            END
            ELSE IF @IsActive = 0 AND
            (
                EXISTS
                (
                    SELECT 1
                    FROM dbo.Users
                    WHERE BranchId = @BranchId
                      AND Role = 'EMPLOYEE'
                      AND IsActive = 1
                )
                OR
                EXISTS
                (
                    SELECT 1
                    FROM dbo.Counters
                    WHERE BranchId = @BranchId
                      AND IsActive = 1
                )
            )
            BEGIN
                SELECT 2 AS Result;
            END
            ELSE
            BEGIN
                UPDATE dbo.Branches
                SET IsActive = @IsActive
                WHERE BranchId = @BranchId
                  AND OrganizationId = @OrganizationId;

                SELECT 1 AS Result;
            END;
            """;

        try
        {
            await using var connection =
                _dbConnectionFactory.CreateConnection();

            await connection.OpenAsync(cancellationToken);

            await using var command = new SqlCommand(sql, connection);

            command.Parameters.Add(
                "@BranchId", SqlDbType.Int).Value = branchId;

            command.Parameters.Add(
                "@OrganizationId", SqlDbType.Int).Value = organizationId;

            command.Parameters.Add(
                "@IsActive", SqlDbType.Bit).Value = request.IsActive;

            int result = Convert.ToInt32(
                await command.ExecuteScalarAsync(cancellationToken));

            if (result == 0)
            {
                return NotFound(new
                {
                    message = "Branch not found."
                });
            }

            if (result == 2)
            {
                return Conflict(new
                {
                    message = "Deactivate all employees and counters in this branch before deactivating the branch."
                });
            }

            return Ok(new
            {
                message = request.IsActive
                    ? "Branch activated successfully."
                    : "Branch deactivated successfully."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error changing status of branch {BranchId}",
                branchId);

            return StatusCode(500, new
            {
                message = "An unexpected error occurred while updating branch status."
            });
        }
    }

    private bool TryGetOrganizationId(out int organizationId)
    {
        var claim = User.FindFirst("organizationId")?.Value;

        return int.TryParse(claim, out organizationId)
            && organizationId > 0;
    }

    private static BranchResponse ReadBranch(SqlDataReader reader)
    {
        return new BranchResponse
        {
            BranchId = reader.GetInt32(
                reader.GetOrdinal("BranchId")),

            OrganizationId = reader.GetInt32(
                reader.GetOrdinal("OrganizationId")),

            BranchName = reader.GetString(
                reader.GetOrdinal("BranchName")),

            Address = reader.IsDBNull(reader.GetOrdinal("Address"))
                ? null
                : reader.GetString(reader.GetOrdinal("Address")),

            PhoneNumber = reader.IsDBNull(
                reader.GetOrdinal("PhoneNumber"))
                ? null
                : reader.GetString(reader.GetOrdinal("PhoneNumber")),

            IsActive = reader.GetBoolean(
                reader.GetOrdinal("IsActive")),

            CreatedAt = reader.GetDateTime(
                reader.GetOrdinal("CreatedAt")),

            EmployeeCount = reader.GetInt32(
                reader.GetOrdinal("EmployeeCount")),

            CounterCount = reader.GetInt32(
                reader.GetOrdinal("CounterCount"))
        };
    }
}
