
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using QLess.Api.Data;
using QLess.Api.Services;
using System.Text;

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
