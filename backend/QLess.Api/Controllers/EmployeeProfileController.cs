using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using QLess.Api.Data;
using QLess.Api.DTOs.Employee;
using System;
using System.Data;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;

namespace QLess.Api.Controllers;

[ApiController]
[Authorize(Roles = "EMPLOYEE")]
[Route("api/employee/profile")]
public class EmployeeProfileController : ControllerBase
{
    private readonly DbConnectionFactory _dbConnectionFactory;
    private readonly ILogger<EmployeeProfileController> _logger;

    public EmployeeProfileController(
        DbConnectionFactory dbConnectionFactory,
        ILogger<EmployeeProfileController> logger)
    {
        _dbConnectionFactory = dbConnectionFactory;
        _logger = logger;
    }

    // The employee and organization IDs always come from the JWT,
    // never from the request body.
    private bool TryGetIdentity(
        out int employeeId,
        out int organizationId)
    {
        organizationId = 0;

        return int.TryParse(
                   User.FindFirstValue(ClaimTypes.NameIdentifier),
                   out employeeId)
               && int.TryParse(
                   User.FindFirst("organizationId")?.Value,
                   out organizationId);
    }

    // GET: api/employee/profile
    [HttpGet]
    public async Task<IActionResult> GetProfile(
        CancellationToken cancellationToken)
    {
        if (!TryGetIdentity(out int employeeId, out int organizationId))
        {
            _logger.LogWarning(
                "Employee profile request has no valid identity claims.");

            return Forbid();
        }

        const string profileSql = """
            SELECT
                u.UserId,
                u.FullName,
                u.Email,
                u.PhoneNumber,
                u.Role,
                u.IsActive,
                u.MfaEnabled,
                u.MfaEnabledAt,
                u.CreatedAt,

                o.OrganizationId,
                o.OrganizationName,

                b.BranchId,
                b.BranchName,
                b.Address AS BranchAddress,
                b.PhoneNumber AS BranchPhoneNumber,
                b.IsActive AS BranchIsActive,

                c.CounterId,
                c.CounterName,
                c.CounterNumber,
                c.IsActive AS CounterIsActive,
                c.ServiceName AS CounterServiceName

            FROM dbo.Users u

            INNER JOIN dbo.Organizations o
                ON o.OrganizationId = u.OrganizationId

            INNER JOIN dbo.Branches b
                ON b.BranchId = u.BranchId
               AND b.OrganizationId = u.OrganizationId

            -- An employee normally has one counter; prefer an active one.
            OUTER APPLY (
                SELECT TOP (1)
                    ct.CounterId,
                    ct.CounterName,
                    ct.CounterNumber,
                    ct.IsActive,
                    s.ServiceName
                FROM dbo.Counters ct
                INNER JOIN dbo.Services s
                    ON s.ServiceId = ct.ServiceId
                   AND s.OrganizationId = u.OrganizationId
                WHERE ct.AssignedStaffId = u.UserId
                  AND ct.BranchId = u.BranchId
                ORDER BY ct.IsActive DESC, ct.CounterId
            ) c

            WHERE u.UserId = @EmployeeId
              AND u.OrganizationId = @OrganizationId
              AND u.Role = 'EMPLOYEE'
              AND u.IsActive = 1;

            SELECT
                s.ServiceId,
                s.ServiceName,
                s.IsActive,
                es.AssignedAt
            FROM dbo.EmployeeServices es
            INNER JOIN dbo.Services s
                ON s.ServiceId = es.ServiceId
               AND s.OrganizationId = es.OrganizationId
            WHERE es.EmployeeUserId = @EmployeeId
              AND es.OrganizationId = @OrganizationId
            ORDER BY s.ServiceName;
            """;

        try
        {
            await using var connection =
                _dbConnectionFactory.CreateConnection();

            await connection.OpenAsync(cancellationToken);

            await using var command =
                new SqlCommand(profileSql, connection);

            command.Parameters.Add(
                "@EmployeeId", SqlDbType.Int).Value = employeeId;

            command.Parameters.Add(
                "@OrganizationId", SqlDbType.Int).Value = organizationId;

            await using var reader =
                await command.ExecuteReaderAsync(cancellationToken);

            if (!await reader.ReadAsync(cancellationToken))
            {
                return Forbid();
            }

            var profile = new EmployeeProfileResponse
            {
                UserId = reader.GetInt32(reader.GetOrdinal("UserId")),
                FullName = reader.GetString(reader.GetOrdinal("FullName")),
                Email = reader.GetString(reader.GetOrdinal("Email")),
                PhoneNumber = GetNullableString(reader, "PhoneNumber"),
                Role = reader.GetString(reader.GetOrdinal("Role")),
                IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive")),
                MfaEnabled = reader.GetBoolean(reader.GetOrdinal("MfaEnabled")),
                MfaEnabledAt = GetNullableDateTime(reader, "MfaEnabledAt"),
                CreatedAt = reader.GetDateTime(reader.GetOrdinal("CreatedAt")),

                OrganizationId = reader.GetInt32(reader.GetOrdinal("OrganizationId")),
                OrganizationName = reader.GetString(reader.GetOrdinal("OrganizationName")),

                BranchId = reader.GetInt32(reader.GetOrdinal("BranchId")),
                BranchName = reader.GetString(reader.GetOrdinal("BranchName")),
                BranchAddress = GetNullableString(reader, "BranchAddress"),
                BranchPhoneNumber = GetNullableString(reader, "BranchPhoneNumber"),
                BranchIsActive = reader.GetBoolean(reader.GetOrdinal("BranchIsActive")),

                CounterId = GetNullableInt(reader, "CounterId"),
                CounterName = GetNullableString(reader, "CounterName"),
                CounterNumber = GetNullableInt(reader, "CounterNumber"),
                CounterIsActive = GetNullableBool(reader, "CounterIsActive"),
                CounterServiceName = GetNullableString(reader, "CounterServiceName")
            };

            if (await reader.NextResultAsync(cancellationToken))
            {
                while (await reader.ReadAsync(cancellationToken))
                {
                    profile.AssignedServices.Add(
                        new EmployeeProfileServiceResponse
                        {
                            ServiceId = reader.GetInt32(0),
                            ServiceName = reader.GetString(1),
                            IsActive = reader.GetBoolean(2),
                            AssignedAt = reader.GetDateTime(3)
                        });
                }
            }

            return Ok(profile);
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
                "Error retrieving profile for employee {EmployeeId}.",
                employeeId);

            return StatusCode(500, new
            {
                message = "An error occurred while retrieving your profile."
            });
        }
    }

    // PUT: api/employee/profile
    [HttpPut]
    public async Task<IActionResult> UpdateProfile(
        [FromBody] UpdateEmployeeProfileRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetIdentity(out int employeeId, out int organizationId))
        {
            return Forbid();
        }

        var fullName = request.FullName.Trim();

        if (fullName.Length < 2)
        {
            return BadRequest(new
            {
                message = "Full name must contain at least 2 characters."
            });
        }

        var phoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber)
            ? null
            : request.PhoneNumber.Trim();

        const string sql = """
            UPDATE dbo.Users
            SET
                FullName = @FullName,
                PhoneNumber = @PhoneNumber
            WHERE UserId = @EmployeeId
              AND OrganizationId = @OrganizationId
              AND Role = 'EMPLOYEE'
              AND IsActive = 1;

            SELECT @@ROWCOUNT;
            """;

        try
        {
            await using var connection =
                _dbConnectionFactory.CreateConnection();

            await connection.OpenAsync(cancellationToken);

            await using var command = new SqlCommand(sql, connection);

            command.Parameters.Add(
                "@FullName", SqlDbType.NVarChar, 150).Value = fullName;

            command.Parameters.Add(
                "@PhoneNumber", SqlDbType.NVarChar, 20).Value =
                (object?)phoneNumber ?? DBNull.Value;

            command.Parameters.Add(
                "@EmployeeId", SqlDbType.Int).Value = employeeId;

            command.Parameters.Add(
                "@OrganizationId", SqlDbType.Int).Value = organizationId;

            var rowsAffected = Convert.ToInt32(
                await command.ExecuteScalarAsync(cancellationToken));

            if (rowsAffected == 0)
            {
                return Forbid();
            }

            return Ok(new
            {
                message = "Your profile has been updated.",
                fullName,
                phoneNumber
            });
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
                "Error updating profile for employee {EmployeeId}.",
                employeeId);

            return StatusCode(500, new
            {
                message = "An error occurred while updating your profile."
            });
        }
    }

    // PATCH: api/employee/profile/password
    [HttpPatch("password")]
    public async Task<IActionResult> ChangePassword(
        [FromBody] ChangeEmployeePasswordRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetIdentity(out int employeeId, out int organizationId))
        {
            return Forbid();
        }

        if (request.NewPassword == request.CurrentPassword)
        {
            return BadRequest(new
            {
                message = "The new password must be different from the current password."
            });
        }

        await using var connection =
            _dbConnectionFactory.CreateConnection();

        await connection.OpenAsync(cancellationToken);

        await using var transaction =
            (SqlTransaction)await connection.BeginTransactionAsync(
                cancellationToken);

        try
        {
            const string selectSql = """
                SELECT PasswordHash
                FROM dbo.Users WITH (UPDLOCK, HOLDLOCK)
                WHERE UserId = @EmployeeId
                  AND OrganizationId = @OrganizationId
                  AND Role = 'EMPLOYEE'
                  AND IsActive = 1;
                """;

            string? currentHash;

            await using (var command = new SqlCommand(
                selectSql, connection, transaction))
            {
                command.Parameters.Add(
                    "@EmployeeId", SqlDbType.Int).Value = employeeId;

                command.Parameters.Add(
                    "@OrganizationId", SqlDbType.Int).Value = organizationId;

                currentHash = await command.ExecuteScalarAsync(
                    cancellationToken) as string;
            }

            if (currentHash is null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Forbid();
            }

            if (!VerifyPassword(request.CurrentPassword, currentHash))
            {
                await transaction.RollbackAsync(cancellationToken);

                return BadRequest(new
                {
                    message = "The current password is incorrect."
                });
            }

            const string updateSql = """
                UPDATE dbo.Users
                SET
                    PasswordHash = @PasswordHash,
                    MustChangePassword = 0
                WHERE UserId = @EmployeeId;
                """;

            await using (var command = new SqlCommand(
                updateSql, connection, transaction))
            {
                command.Parameters.Add(
                    "@PasswordHash", SqlDbType.NVarChar, 255).Value =
                    BCrypt.Net.BCrypt.HashPassword(request.NewPassword);

                command.Parameters.Add(
                    "@EmployeeId", SqlDbType.Int).Value = employeeId;

                await command.ExecuteNonQueryAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);

            return Ok(new
            {
                message = "Your password has been changed."
            });
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            try
            {
                await transaction.RollbackAsync(CancellationToken.None);
            }
            catch
            {
                // The transaction may already be closed.
            }

            _logger.LogError(
                ex,
                "Error changing password for employee {EmployeeId}.",
                employeeId);

            return StatusCode(500, new
            {
                message = "An error occurred while changing your password."
            });
        }
    }

    private static bool VerifyPassword(string password, string hash)
    {
        try
        {
            return BCrypt.Net.BCrypt.Verify(password, hash);
        }
        catch (BCrypt.Net.SaltParseException)
        {
            // A stored value that is not a valid BCrypt hash never matches.
            return false;
        }
    }

    private static string? GetNullableString(SqlDataReader reader, string column)
    {
        int ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
    }

    private static int? GetNullableInt(SqlDataReader reader, string column)
    {
        int ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? null : reader.GetInt32(ordinal);
    }

    private static bool? GetNullableBool(SqlDataReader reader, string column)
    {
        int ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? null : reader.GetBoolean(ordinal);
    }

    private static DateTime? GetNullableDateTime(SqlDataReader reader, string column)
    {
        int ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? null : reader.GetDateTime(ordinal);
    }
}
