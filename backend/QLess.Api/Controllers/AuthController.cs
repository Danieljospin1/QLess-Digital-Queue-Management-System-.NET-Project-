
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using OtpNet;
using QLess.Api.Data;
using QLess.Api.DTOs.Auth;
using QLess.Api.Services;
using System;
using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace QLess.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly DbConnectionFactory _dbFactory;
    private readonly JwtTokenService _jwtTokenService;
    private readonly IDataProtector _totpProtector;
    private readonly ILogger<AuthController> _logger;
    private readonly MfaEnrollmentTokenService _enrollmentTokenService;

    private const int MaxMfaAttempts = 5;
    private const int ChallengeExpirationMinutes = 5;

    public AuthController(
        DbConnectionFactory dbFactory,
        JwtTokenService jwtTokenService,
        IDataProtectionProvider dataProtectionProvider,
        ILogger<AuthController> logger,
        MfaEnrollmentTokenService enrollmentTokenService)
    {
        _dbFactory = dbFactory;
        _jwtTokenService = jwtTokenService;
        _totpProtector = dataProtectionProvider.CreateProtector(
            "QLess.MFA.TOTP.v1");
        _logger = logger;
        _enrollmentTokenService = enrollmentTokenService;
    }

    // ---------------------------------------------------------
    // POST: /api/auth/register-customer
    // Public customer self-registration.
    // Customers are not associated with an organization or branch.
    // ---------------------------------------------------------

    [HttpPost("register-customer")]
    public async Task<IActionResult> RegisterCustomer(
        [FromBody] RegisterCustomerRequest request,
        CancellationToken cancellationToken)
    {
        var fullName = request.FullName.Trim();
        var email = request.Email.Trim();

        var phoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber)
            ? null
            : request.PhoneNumber.Trim();

        if (fullName.Length < 2 || email.Length == 0)
        {
            return BadRequest(new
            {
                message = "A valid full name and email address are required."
            });
        }

        // Role, organization and branch are controlled by the server.
        var passwordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);

        const string sql = """
            INSERT INTO dbo.Users
            (
                FullName,
                Email,
                PhoneNumber,
                PasswordHash,
                Role,
                OrganizationId,
                BranchId,
                MfaEnabled,
                IsActive,
                MustChangePassword
            )
            OUTPUT INSERTED.UserId, INSERTED.CreatedAt
            VALUES
            (
                @FullName,
                @Email,
                @PhoneNumber,
                @PasswordHash,
                'CUSTOMER',
                NULL,
                NULL,
                0,
                1,
                0
            );
            """;

        try
        {
            await using var connection = _dbFactory.CreateConnection();
            await connection.OpenAsync(cancellationToken);

            int customerId;
            DateTime createdAt;

            await using (var command = new SqlCommand(sql, connection))
            {
                command.Parameters.Add(
                    "@FullName", SqlDbType.NVarChar, 150).Value = fullName;

                command.Parameters.Add(
                    "@Email", SqlDbType.NVarChar, 150).Value = email;

                command.Parameters.Add(
                    "@PhoneNumber", SqlDbType.NVarChar, 20).Value =
                    (object?)phoneNumber ?? DBNull.Value;

                command.Parameters.Add(
                    "@PasswordHash", SqlDbType.NVarChar, 255).Value =
                    passwordHash;

                await using var reader = await command.ExecuteReaderAsync(
                    cancellationToken);

                if (!await reader.ReadAsync(cancellationToken))
                {
                    throw new InvalidOperationException(
                        "Customer registration did not return the inserted user.");
                }

                customerId = reader.GetInt32(
                    reader.GetOrdinal("UserId"));

                createdAt = reader.GetDateTime(
                    reader.GetOrdinal("CreatedAt"));
            }

            return StatusCode(StatusCodes.Status201Created, new
            {
                message = "Customer account created successfully. You can now log in.",
                customer = new
                {
                    userId = customerId,
                    fullName,
                    email,
                    phoneNumber,
                    role = "CUSTOMER",
                    createdAt
                }
            });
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
            _logger.LogError(ex, "Customer registration failed.");

            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new
                {
                    message = "An unexpected error occurred during customer registration."
                });
        }
    }

    // ---------------------------------------------------------
    // POST: /api/auth/login
    // Supports CUSTOMER, EMPLOYEE and ADMIN.
    // ---------------------------------------------------------

    [HttpPost("login")]
    public async Task<IActionResult> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var connection = _dbFactory.CreateConnection();
            await connection.OpenAsync(cancellationToken);

            const string sql = """
                SELECT
                    UserId,
                    FullName,
                    Email,
                    PasswordHash,
                    Role,
                    OrganizationId,
                    MfaEnabled,
                    IsActive,
                    BranchId
                FROM dbo.Users
                WHERE Email = @Email;
                """;

            int userId;
            string fullName;
            string email;
            string passwordHash;
            string role;
            int? organizationId;
            int? branchId;
            bool mfaEnabled;
            bool isActive;

            await using (var command = new SqlCommand(sql, connection))
            {
                command.Parameters.Add(
                    "@Email", SqlDbType.NVarChar, 150).Value =
                    request.Email.Trim();

                await using var reader =
                    await command.ExecuteReaderAsync(cancellationToken);

                if (!await reader.ReadAsync(cancellationToken))
                {
                    return Unauthorized(new
                    {
                        message = "Invalid email or password."
                    });
                }

                userId = reader.GetInt32(
                    reader.GetOrdinal("UserId"));

                fullName = reader.GetString(
                    reader.GetOrdinal("FullName"));

                email = reader.GetString(
                    reader.GetOrdinal("Email"));

                passwordHash = reader.GetString(
                    reader.GetOrdinal("PasswordHash"));

                role = reader.GetString(
                    reader.GetOrdinal("Role"));

                int organizationOrdinal =
                    reader.GetOrdinal("OrganizationId");

                organizationId = reader.IsDBNull(organizationOrdinal)
                    ? null
                    : reader.GetInt32(organizationOrdinal);

                int branchOrdinal =
                    reader.GetOrdinal("BranchId");

                branchId = reader.IsDBNull(branchOrdinal)
                    ? null
                    : reader.GetInt32(branchOrdinal);

                mfaEnabled = reader.GetBoolean(
                    reader.GetOrdinal("MfaEnabled"));

                isActive = reader.GetBoolean(
                    reader.GetOrdinal("IsActive"));
            }

            if (!BCrypt.Net.BCrypt.Verify(
                request.Password, passwordHash))
            {
                return Unauthorized(new
                {
                    message = "Invalid email or password."
                });
            }

            // Only supported roles can authenticate.
            if (role != "CUSTOMER" &&
                role != "EMPLOYEE" &&
                role != "ADMIN")
            {
                return Unauthorized(new
                {
                    message = "Invalid email or password."
                });
            }

            if (!isActive)
            {
                return StatusCode(
                    StatusCodes.Status403Forbidden,
                    new
                    {
                        message = "This account is inactive."
                    });
            }

            // Employees without MFA must complete enrollment.
            if (role == "EMPLOYEE" && !mfaEnabled)
            {
                var onboardingToken =
                    MfaEnrollmentTokenService.GenerateToken();

                await _enrollmentTokenService.CreateOnboardingSessionAsync(
                    connection,
                    userId,
                    onboardingToken,
                    cancellationToken);

                return Ok(new
                {
                    message = "Password verified. Complete employee MFA enrollment.",
                    requiresEnrollment = true,
                    enrollmentType = "EMPLOYEE_MFA",
                    onboardingToken,
                    expiresInSeconds = 6000,
                    user = new
                    {
                        userId,
                        fullName,
                        email,
                        role,
                        branchId,
                        organizationId
                    }
                });
            }

            // Administrators must complete MFA enrollment first.
            if (role == "ADMIN" && !mfaEnabled)
            {
                return StatusCode(
                    StatusCodes.Status403Forbidden,
                    new
                    {
                        message = "MFA enrollment must be completed before login."
                    });
            }

            // Customers without MFA receive a JWT directly.
            if (role == "CUSTOMER" && !mfaEnabled)
            {
                var jwt = _jwtTokenService.GenerateToken(
                    userId,
                    fullName,
                    email,
                    role,
                    organizationId,
                    branchId);

                return Ok(new
                {
                    message = "Login successful.",
                    requiresMfa = false,
                    accessToken = jwt,
                    tokenType = "Bearer",
                    expiresIn = 900,
                    expiresInMinutes = 15,
                    user = new
                    {
                        userId,
                        fullName,
                        email,
                        role,
                        branchId,
                        organizationId
                    }
                });
            }

            // Accounts with MFA must complete the authenticator challenge.
            var challengeToken = Convert.ToBase64String(
                RandomNumberGenerator.GetBytes(32))
                .TrimEnd('=')
                .Replace('+', '-')
                .Replace('/', '_');

            var tokenHash = SHA256.HashData(
                Encoding.UTF8.GetBytes(challengeToken));

            const string insertSql = """
                INSERT INTO dbo.MfaLoginSessions
                (
                    SessionId,
                    UserId,
                    TokenHash,
                    ExpiresAt
                )
                VALUES
                (
                    @SessionId,
                    @UserId,
                    @TokenHash,
                    DATEADD(
                        MINUTE,
                        @ExpirationMinutes,
                        SYSUTCDATETIME()
                    )
                );
                """;

            await using (var command = new SqlCommand(
                insertSql, connection))
            {
                command.Parameters.Add(
                    "@SessionId", SqlDbType.UniqueIdentifier).Value =
                    Guid.NewGuid();

                command.Parameters.Add(
                    "@UserId", SqlDbType.Int).Value = userId;

                command.Parameters.Add(
                    "@TokenHash", SqlDbType.Binary, 32).Value =
                    tokenHash;

                command.Parameters.Add(
                    "@ExpirationMinutes", SqlDbType.Int).Value =
                    ChallengeExpirationMinutes;

                await command.ExecuteNonQueryAsync(cancellationToken);
            }

            return Ok(new
            {
                message = "Password verified. Complete MFA verification.",
                requiresMfa = true,
                loginChallengeToken = challengeToken,
                expiresInSeconds = ChallengeExpirationMinutes * 60
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Login failed.");

            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new
                {
                    message = "An unexpected error occurred during login."
                });
        }
    }

    // ---------------------------------------------------------
    // POST: /api/auth/verify-mfa
    // Supports every role that has an MFA challenge.
    // ---------------------------------------------------------

    [HttpPost("verify-mfa")]
    public async Task<IActionResult> VerifyMfa(
        [FromBody] MfaVerificationRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var tokenHash = SHA256.HashData(
                Encoding.UTF8.GetBytes(request.LoginChallengeToken));

            await using var connection = _dbFactory.CreateConnection();
            await connection.OpenAsync(cancellationToken);

            await using var transaction =
                (SqlTransaction)await connection.BeginTransactionAsync(
                    cancellationToken);

            try
            {
                const string selectSql = """
                    SELECT
                        s.SessionId,
                        s.UserId,
                        s.AttemptCount,
                        u.FullName,
                        u.Email,
                        u.OrganizationId,
                        u.Role,
                        u.BranchId,
                        u.TotpSecretEncrypted
                    FROM dbo.MfaLoginSessions s WITH (UPDLOCK, HOLDLOCK)
                    INNER JOIN dbo.Users u WITH (UPDLOCK, HOLDLOCK)
                        ON s.UserId = u.UserId
                    WHERE s.TokenHash = @TokenHash
                      AND s.ConsumedAt IS NULL
                      AND s.ExpiresAt > SYSUTCDATETIME()
                      AND s.AttemptCount < @MaxAttempts
                      AND u.MfaEnabled = 1
                      AND u.IsActive = 1
                      AND u.Role IN ('ADMIN', 'EMPLOYEE', 'CUSTOMER');
                    """;

                Guid sessionId;
                int userId;
                int attemptCount;
                string fullName;
                string email;
                string role;
                int? organizationId;
                int? branchId;
                string encryptedTotpSecret;

                await using (var command = new SqlCommand(
                    selectSql, connection, transaction))
                {
                    command.Parameters.Add(
                        "@TokenHash", SqlDbType.Binary, 32).Value =
                        tokenHash;

                    command.Parameters.Add(
                        "@MaxAttempts", SqlDbType.Int).Value =
                        MaxMfaAttempts;

                    await using var reader =
                        await command.ExecuteReaderAsync(cancellationToken);

                    if (!await reader.ReadAsync(cancellationToken))
                    {
                        // Dispose the reader before rolling back.
                        await reader.DisposeAsync();

                        await transaction.RollbackAsync(
                            CancellationToken.None);

                        return Unauthorized(new
                        {
                            message = "Invalid or expired login challenge."
                        });
                    }

                    sessionId = reader.GetGuid(
                        reader.GetOrdinal("SessionId"));

                    userId = reader.GetInt32(
                        reader.GetOrdinal("UserId"));

                    attemptCount = reader.GetInt32(
                        reader.GetOrdinal("AttemptCount"));

                    fullName = reader.GetString(
                        reader.GetOrdinal("FullName"));

                    email = reader.GetString(
                        reader.GetOrdinal("Email"));

                    role = reader.GetString(
                        reader.GetOrdinal("Role"));

                    int organizationOrdinal =
                        reader.GetOrdinal("OrganizationId");

                    organizationId = reader.IsDBNull(organizationOrdinal)
                        ? null
                        : reader.GetInt32(organizationOrdinal);

                    int branchOrdinal =
                        reader.GetOrdinal("BranchId");

                    branchId = reader.IsDBNull(branchOrdinal)
                        ? null
                        : reader.GetInt32(branchOrdinal);

                    int secretOrdinal =
                        reader.GetOrdinal("TotpSecretEncrypted");

                    if (reader.IsDBNull(secretOrdinal))
                    {
                        await reader.DisposeAsync();

                        await transaction.RollbackAsync(
                            CancellationToken.None);

                        return Unauthorized(new
                        {
                            message = "MFA is not configured for this account."
                        });
                    }

                    encryptedTotpSecret = reader.GetString(secretOrdinal);
                }

                var secretBase32 = _totpProtector.Unprotect(
                    encryptedTotpSecret);

                var secretBytes = Base32Encoding.ToBytes(secretBase32);

                var totp = new Totp(secretBytes);

                var isValidCode = totp.VerifyTotp(
                    request.Code,
                    out _,
                    VerificationWindow.RfcSpecifiedNetworkDelay);

                if (!isValidCode)
                {
                    var newAttemptCount = attemptCount + 1;

                    const string failedAttemptSql = """
                        UPDATE dbo.MfaLoginSessions
                        SET
                            AttemptCount = @AttemptCount,
                            ConsumedAt = CASE
                                WHEN @AttemptCount >= @MaxAttempts
                                THEN SYSUTCDATETIME()
                                ELSE ConsumedAt
                            END
                        WHERE SessionId = @SessionId;
                        """;

                    await using var command = new SqlCommand(
                        failedAttemptSql, connection, transaction);

                    command.Parameters.Add(
                        "@AttemptCount", SqlDbType.Int).Value =
                        newAttemptCount;

                    command.Parameters.Add(
                        "@MaxAttempts", SqlDbType.Int).Value =
                        MaxMfaAttempts;

                    command.Parameters.Add(
                        "@SessionId", SqlDbType.UniqueIdentifier).Value =
                        sessionId;

                    await command.ExecuteNonQueryAsync(cancellationToken);

                    await transaction.CommitAsync(cancellationToken);

                    return Unauthorized(new
                    {
                        message = newAttemptCount >= MaxMfaAttempts
                            ? "Too many incorrect attempts. Please log in again."
                            : "Invalid authenticator code.",
                        remainingAttempts = Math.Max(
                            0, MaxMfaAttempts - newAttemptCount)
                    });
                }

                // Consume the challenge so it cannot be reused.
                const string consumeSql = """
                    UPDATE dbo.MfaLoginSessions
                    SET ConsumedAt = SYSUTCDATETIME()
                    WHERE SessionId = @SessionId
                      AND ConsumedAt IS NULL;
                    """;

                await using (var command = new SqlCommand(
                    consumeSql, connection, transaction))
                {
                    command.Parameters.Add(
                        "@SessionId", SqlDbType.UniqueIdentifier).Value =
                        sessionId;

                    var affectedRows = await command.ExecuteNonQueryAsync(
                        cancellationToken);

                    if (affectedRows != 1)
                    {
                        await transaction.RollbackAsync(
                            CancellationToken.None);

                        return Unauthorized(new
                        {
                            message = "Login challenge has already been used."
                        });
                    }
                }

                var jwt = _jwtTokenService.GenerateToken(
                    userId,
                    fullName,
                    email,
                    role,
                    organizationId,
                    branchId);

                await transaction.CommitAsync(cancellationToken);

                return Ok(new
                {
                    message = "Authentication successful.",
                    accessToken = jwt,
                    tokenType = "Bearer",
                    expiresIn = 900,
                    expiresInMinutes = 15,
                    user = new
                    {
                        userId,
                        fullName,
                        email,
                        role,
                        organizationId,
                        branchId
                    }
                });
            }
            catch
            {
                await transaction.RollbackAsync(CancellationToken.None);
                throw;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "MFA verification failed.");

            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new
                {
                    message = "An unexpected error occurred during MFA verification."
                });
        }
    }
}
