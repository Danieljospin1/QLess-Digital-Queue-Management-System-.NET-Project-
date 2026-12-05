
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using QLess.Api.Data;
using QLess.Api.Services;
using System.Text;
using System.Collections.Generic;
using System.Data;

// Make this match the namespace declared in RegisterOrganizationRequest.cs.
using QLess.backend.QLess.Api.DTOs.Organizations;

namespace QLess.Api.Controllers;

[ApiController]
[Route("api/organizations")]
public class OrganizationsController : ControllerBase
{
    private readonly DbConnectionFactory _dbFactory;
    private readonly MfaEnrollmentTokenService _enrollmentTokens;
    private readonly ILogger<OrganizationsController> _logger;

    public OrganizationsController(
        DbConnectionFactory dbFactory,
        MfaEnrollmentTokenService enrollmentTokens,
        ILogger<OrganizationsController> logger)
    {
        _dbFactory = dbFactory;
        _enrollmentTokens = enrollmentTokens;
        _logger = logger;
    }


    // GET: api/organizations
    // Public list of organizations.
    [HttpGet]
    public async Task<IActionResult> GetOrganizations(
        CancellationToken cancellationToken)
    {
        const string sql = """
        SELECT
            OrganizationId,
            OrganizationName,
            Address,
            PhoneNumber
        FROM dbo.Organizations
        ORDER BY OrganizationName;
        """;

        try
        {
            var organizations = new List<object>();

            await using var connection = _dbFactory.CreateConnection();
            await connection.OpenAsync(cancellationToken);

            await using var command = new SqlCommand(sql, connection);

            await using var reader =
                await command.ExecuteReaderAsync(cancellationToken);

            while (await reader.ReadAsync(cancellationToken))
            {
                organizations.Add(new
                {
                    OrganizationId = reader.GetInt32(
                        reader.GetOrdinal("OrganizationId")),

                    OrganizationName = reader.GetString(
                        reader.GetOrdinal("OrganizationName")),

                    Address = reader.IsDBNull(reader.GetOrdinal("Address"))
                        ? null
                        : reader.GetString(reader.GetOrdinal("Address")),

                    PhoneNumber = reader.IsDBNull(
                        reader.GetOrdinal("PhoneNumber"))
                        ? null
                        : reader.GetString(reader.GetOrdinal("PhoneNumber"))
                });
            }

            return Ok(organizations);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving organizations.");

            return StatusCode(500, new
            {
                message = "An unexpected error occurred while retrieving organizations."
            });
        }
    }


    // GET: api/organizations/{id}
    // Public details of one organization.
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetOrganization(
        int id,
        CancellationToken cancellationToken)
    {
        const string sql = """
        SELECT
            OrganizationId,
            OrganizationName,
            Email,
            PhoneNumber,
            Address,
            TimeZoneId,
            CreatedAt
        FROM dbo.Organizations
        WHERE OrganizationId = @OrganizationId;
        """;

        try
        {
            await using var connection = _dbFactory.CreateConnection();
            await connection.OpenAsync(cancellationToken);

            await using var command = new SqlCommand(sql, connection);

            command.Parameters.Add(
                "@OrganizationId", SqlDbType.Int).Value = id;

            await using var reader =
                await command.ExecuteReaderAsync(cancellationToken);

            if (!await reader.ReadAsync(cancellationToken))
            {
                return NotFound(new
                {
                    message = "Organization not found."
                });
            }

            var organization = new
            {
                OrganizationId = reader.GetInt32(
                    reader.GetOrdinal("OrganizationId")),

                OrganizationName = reader.GetString(
                    reader.GetOrdinal("OrganizationName")),

                Email = reader.GetString(
                    reader.GetOrdinal("Email")),

                PhoneNumber = reader.IsDBNull(
                    reader.GetOrdinal("PhoneNumber"))
                    ? null
                    : reader.GetString(reader.GetOrdinal("PhoneNumber")),

                Address = reader.IsDBNull(reader.GetOrdinal("Address"))
                    ? null
                    : reader.GetString(reader.GetOrdinal("Address")),

                TimeZoneId = reader.GetString(
                    reader.GetOrdinal("TimeZoneId")),

                CreatedAt = reader.GetDateTime(
                    reader.GetOrdinal("CreatedAt"))
            };

            return Ok(organization);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error retrieving organization {OrganizationId}.",
                id);

            return StatusCode(500, new
            {
                message = "An unexpected error occurred while retrieving the organization."
            });
        }
    }


    // GET: api/organizations/{id}/branches
    // Public list of active branches belonging to an organization.
    [HttpGet("{id:int}/branches")]
    public async Task<IActionResult> GetOrganizationBranches(
        int id,
        CancellationToken cancellationToken)
    {
        const string sql = """
        SELECT
            BranchId,
            OrganizationId,
            BranchName,
            Address,
            PhoneNumber
        FROM dbo.Branches
        WHERE OrganizationId = @OrganizationId
          AND IsActive = 1
        ORDER BY BranchName;
        """;

        try
        {
            await using var connection = _dbFactory.CreateConnection();
            await connection.OpenAsync(cancellationToken);

            // Distinguish an organization with no active branches
            // from an organization that does not exist.
            if (!await OrganizationExistsAsync(
                connection, id, cancellationToken))
            {
                return NotFound(new
                {
                    message = "Organization not found."
                });
            }

            var branches = new List<object>();

            await using var command = new SqlCommand(sql, connection);

            command.Parameters.Add(
                "@OrganizationId", SqlDbType.Int).Value = id;

            await using var reader =
                await command.ExecuteReaderAsync(cancellationToken);

            while (await reader.ReadAsync(cancellationToken))
            {
                branches.Add(new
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
                        : reader.GetString(reader.GetOrdinal("PhoneNumber"))
                });
            }

            return Ok(branches);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error retrieving branches for organization {OrganizationId}.",
                id);

            return StatusCode(500, new
            {
                message = "An unexpected error occurred while retrieving branches."
            });
        }
    }


    // GET: api/organizations/{id}/branches/{branchId}/services
    // Public list of active services actually offered at this branch.
    [HttpGet("{id:int}/branches/{branchId:int}/services")]
    public async Task<IActionResult> GetBranchServices(
        int id,
        int branchId,
        CancellationToken cancellationToken)
    {
        const string sql = """
        SELECT
            s.ServiceId,
            s.ServiceName,
            s.Description,
            s.EstimatedDuration,
            COUNT(DISTINCT c.CounterId) AS ActiveCounterCount
        FROM dbo.Services s
        INNER JOIN dbo.Counters c
            ON c.ServiceId = s.ServiceId
        INNER JOIN dbo.Branches b
            ON b.BranchId = c.BranchId
        WHERE s.OrganizationId = @OrganizationId
          AND b.BranchId = @BranchId
          AND b.OrganizationId = @OrganizationId
          AND b.IsActive = 1
          AND s.IsActive = 1
          AND c.IsActive = 1
        GROUP BY
            s.ServiceId,
            s.ServiceName,
            s.Description,
            s.EstimatedDuration
        ORDER BY s.ServiceName;
        """;

        try
        {
            await using var connection = _dbFactory.CreateConnection();
            await connection.OpenAsync(cancellationToken);

            if (!await OrganizationExistsAsync(
                connection, id, cancellationToken))
            {
                return NotFound(new
                {
                    message = "Organization not found."
                });
            }

            // The branch must belong to this organization and be active.
            const string branchSql = """
            SELECT COUNT(1)
            FROM dbo.Branches
            WHERE BranchId = @BranchId
              AND OrganizationId = @OrganizationId
              AND IsActive = 1;
            """;

            await using (var branchCommand =
                new SqlCommand(branchSql, connection))
            {
                branchCommand.Parameters.Add(
                    "@BranchId", SqlDbType.Int).Value = branchId;

                branchCommand.Parameters.Add(
                    "@OrganizationId", SqlDbType.Int).Value = id;

                int branchExists = Convert.ToInt32(
                    await branchCommand.ExecuteScalarAsync(cancellationToken));

                if (branchExists == 0)
                {
                    return NotFound(new
                    {
                        message = "Active branch not found in this organization."
                    });
                }
            }

            var services = new List<object>();

            await using var command = new SqlCommand(sql, connection);

            command.Parameters.Add(
                "@OrganizationId", SqlDbType.Int).Value = id;

            command.Parameters.Add(
                "@BranchId", SqlDbType.Int).Value = branchId;

            await using var reader =
                await command.ExecuteReaderAsync(cancellationToken);

            while (await reader.ReadAsync(cancellationToken))
            {
                services.Add(new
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

                    ActiveCounterCount = reader.GetInt32(
                        reader.GetOrdinal("ActiveCounterCount"))
                });
            }

            return Ok(services);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error retrieving services for branch {BranchId}.",
                branchId);

            return StatusCode(500, new
            {
                message = "An unexpected error occurred while retrieving branch services."
            });
        }
    }


    // Checks whether an organization exists using an existing connection.
    private static async Task<bool> OrganizationExistsAsync(
        SqlConnection connection,
        int organizationId,
        CancellationToken cancellationToken)
    {
        const string sql = """
        SELECT COUNT(1)
        FROM dbo.Organizations
        WHERE OrganizationId = @OrganizationId;
        """;

        await using var command = new SqlCommand(sql, connection);

        command.Parameters.Add(
            "@OrganizationId", SqlDbType.Int).Value = organizationId;

        int count = Convert.ToInt32(
            await command.ExecuteScalarAsync(cancellationToken));

        return count > 0;
    }


    [HttpPost("register")]
    public async Task<IActionResult> RegisterOrganization(
        [FromBody] RegisterOrganizationRequest request,
        CancellationToken cancellationToken)
    {
        // BCrypt's password input limit is 72 UTF-8 bytes.
        if (Encoding.UTF8.GetByteCount(request.AdminPassword) > 72)
        {
            return BadRequest(new
            {
                message = "Administrator password must not exceed 72 UTF-8 bytes."
            });
        }

        var passwordHash = BCrypt.Net.BCrypt.HashPassword(request.AdminPassword);
        var enrollmentToken = MfaEnrollmentTokenService.GenerateToken();

        try
        {
            await using var connection = _dbFactory.CreateConnection();
            await connection.OpenAsync(cancellationToken);

            await using var transaction =
                (SqlTransaction)await connection.BeginTransactionAsync(
                    cancellationToken);

            try
            {
                // 1. Create organization.
                const string organizationSql = """
                    INSERT INTO dbo.Organizations
                    (
                        OrganizationName, Email, PhoneNumber, Address, TimeZoneId
                    )
                    OUTPUT INSERTED.OrganizationId
                    VALUES
                    (
                        @OrganizationName, @Email, @PhoneNumber, @Address, @TimeZoneId
                    );
                    """;

                int organizationId;

                await using (var command = new SqlCommand(
                    organizationSql, connection, transaction))
                {
                    command.Parameters.AddWithValue(
                        "@OrganizationName", request.OrganizationName.Trim());

                    command.Parameters.AddWithValue(
                        "@Email", request.OrganizationEmail.Trim());

                    command.Parameters.AddWithValue(
                        "@PhoneNumber",
                        (object?)request.OrganizationPhoneNumber ?? DBNull.Value);

                    command.Parameters.AddWithValue(
                        "@Address",
                        (object?)request.OrganizationAddress ?? DBNull.Value);

                    command.Parameters.AddWithValue(
                        "@TimeZoneId", request.TimeZoneId.Trim());

                    organizationId = (int)(await command.ExecuteScalarAsync(
                        cancellationToken))!;
                }

                // 2. Create the organization's initial Main Branch.
                // The branch inherits the organization's initial address and phone.
                const string branchSql = """
                    INSERT INTO dbo.Branches
                    (
                        OrganizationId,
                        BranchName,
                        Address,
                        PhoneNumber
                    )
                    OUTPUT INSERTED.BranchId
                    VALUES
                    (
                        @OrganizationId,
                        @BranchName,
                        @Address,
                        @PhoneNumber
                    );
                    """;

                int branchId;

                await using (var command = new SqlCommand(
                    branchSql, connection, transaction))
                {
                    command.Parameters.AddWithValue(
                        "@OrganizationId", organizationId);

                    command.Parameters.AddWithValue(
                        "@BranchName", "Main Branch");

                    command.Parameters.AddWithValue(
                        "@Address",
                        (object?)request.OrganizationAddress ?? DBNull.Value);

                    command.Parameters.AddWithValue(
                        "@PhoneNumber",
                        (object?)request.OrganizationPhoneNumber ?? DBNull.Value);

                    branchId = (int)(await command.ExecuteScalarAsync(
                        cancellationToken))!;
                }

                // 3. Create the initial administrator.
                const string userSql = """
                    INSERT INTO dbo.Users
                    (
                        FullName,
                        Email,
                        PhoneNumber,
                        PasswordHash,
                        Role,
                        OrganizationId
                    )
                    OUTPUT INSERTED.UserId
                    VALUES
                    (
                        @FullName,
                        @Email,
                        @PhoneNumber,
                        @PasswordHash,
                        @Role,
                        @OrganizationId
                    );
                    """;

                int adminUserId;

                await using (var command = new SqlCommand(
                    userSql, connection, transaction))
                {
                    command.Parameters.AddWithValue(
                        "@FullName", request.AdminName.Trim());

                    command.Parameters.AddWithValue(
                        "@Email", request.AdminEmail.Trim());

                    command.Parameters.AddWithValue(
                        "@PhoneNumber",
                        (object?)request.AdminPhoneNumber ?? DBNull.Value);

                    command.Parameters.AddWithValue(
                        "@PasswordHash", passwordHash);

                    command.Parameters.AddWithValue("@Role", "ADMIN");

                    command.Parameters.AddWithValue(
                        "@OrganizationId", organizationId);

                    adminUserId = (int)(await command.ExecuteScalarAsync(
                        cancellationToken))!;
                }

                // 4. Create the administrator's MFA enrollment session.
                await _enrollmentTokens.CreateSessionAsync(
                    connection,
                    transaction,
                    adminUserId,
                    enrollmentToken,
                    cancellationToken);

                // 5. Commit all four operations.
                await transaction.CommitAsync(cancellationToken);

                return StatusCode(StatusCodes.Status201Created, new
                {
                    message = "Organization, Main Branch, and administrator registered successfully.",
                    organizationId,
                    branchId,
                    adminUserId,
                    enrollmentToken,
                    nextStep = "Complete administrator MFA setup."
                });
            }
            catch
            {
                // Roll back even if the request cancellation token has been cancelled.
                await transaction.RollbackAsync(CancellationToken.None);
                throw;
            }
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            return Conflict(new
            {
                message = "An organization or user with that email already exists."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Organization registration failed.");

            return StatusCode(StatusCodes.Status500InternalServerError, new
            {
                message = "An unexpected error occurred during registration."
            });
        }
    }
}
