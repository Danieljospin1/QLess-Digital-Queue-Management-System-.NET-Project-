using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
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
[Route("api/auth/admin")]
public class AuthController : ControllerBase
{
    private readonly DbConnectionFactory _dbFactory;
    private readonly JwtTokenService _jwtTokenService;
    private readonly IDataProtector _totpProtector;
    private readonly ILogger<AuthController> _logger;

    private const int MaxMfaAttempts = 5;
    private const int ChallengeExpirationMinutes = 5;

    public AuthController(
        DbConnectionFactory dbFactory,
        JwtTokenService jwtTokenService,
        IDataProtectionProvider dataProtectionProvider,
        ILogger<AuthController> logger)
    {
        _dbFactory = dbFactory;
        _jwtTokenService = jwtTokenService;
        _totpProtector = dataProtectionProvider.CreateProtector(
            "QLess.MFA.TOTP.v1");
        _logger = logger;
    }

    // ---------------------------------------------------------
    // POST: /api/auth/admin/login
    // ---------------------------------------------------------

    [HttpPost("login")]
    public async Task<IActionResult> Login(
        [FromBody] AdminLoginRequest request,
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
                    MfaEnabled
                FROM dbo.Users
                WHERE Email = @Email
                  AND Role = 'ADMIN';
                """;

            int userId;
            string fullName;
            string email;
            string passwordHash;
            int organizationId;
            bool mfaEnabled;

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

                userId = reader.GetInt32(reader.GetOrdinal("UserId"));
                fullName = reader.GetString(reader.GetOrdinal("FullName"));
                email = reader.GetString(reader.GetOrdinal("Email"));
                passwordHash = reader.GetString(reader.GetOrdinal("PasswordHash"));
                organizationId = reader.GetInt32(
                    reader.GetOrdinal("OrganizationId"));
                mfaEnabled = reader.GetBoolean(
                    reader.GetOrdinal("MfaEnabled"));
            }

            // Verify the password using BCrypt.
            if (!BCrypt.Net.BCrypt.Verify(
                request.Password, passwordHash))
            {
                return Unauthorized(new
                {
                    message = "Invalid email or password."
                });
            }

            // Administrators must complete MFA enrollment first.
            if (!mfaEnabled)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    message = "MFA enrollment must be completed before login."
                });
            }

            // Generate a random temporary challenge token.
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
                    DATEADD(MINUTE, @ExpirationMinutes, SYSUTCDATETIME())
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

            // No JWT is issued at this stage.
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
            _logger.LogError(ex, "Administrator login failed.");

            return StatusCode(StatusCodes.Status500InternalServerError, new
            {
                message = "An unexpected error occurred during login."
            });
        }
    }

    // ---------------------------------------------------------
    // POST: /api/auth/admin/verify-mfa
    // ---------------------------------------------------------

    [HttpPost("verify-mfa")]
    public async Task<IActionResult> VerifyMfa(
        [FromBody] AdminMfaVerificationRequest request,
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
                        u.TotpSecretEncrypted
                    FROM dbo.MfaLoginSessions s WITH (UPDLOCK, HOLDLOCK)
                    INNER JOIN dbo.Users u WITH (UPDLOCK, HOLDLOCK)
                        ON s.UserId = u.UserId
                    WHERE s.TokenHash = @TokenHash
                      AND s.ConsumedAt IS NULL
                      AND s.ExpiresAt > SYSUTCDATETIME()
                      AND s.AttemptCount < @MaxAttempts
                      AND u.Role = 'ADMIN'
                      AND u.MfaEnabled = 1;
                    """;

                Guid sessionId;
                int userId;
                int attemptCount;
                string fullName;
                string email;
                int organizationId;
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

                    organizationId = reader.GetInt32(
                        reader.GetOrdinal("OrganizationId"));

                    encryptedTotpSecret = reader.GetString(
                        reader.GetOrdinal("TotpSecretEncrypted"));
                }

                // Decrypt the stored TOTP secret.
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

                // Consume the challenge before issuing the JWT.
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

                // Generate the JWT while the transaction is still open.
                var jwt = _jwtTokenService.GenerateToken(
                    userId,
                    fullName,
                    email,
                    "ADMIN",
                    organizationId);

                await transaction.CommitAsync(cancellationToken);

                return Ok(new
                {
                    message = "Administrator authenticated successfully.",
                    accessToken = jwt,
                    tokenType = "Bearer",
                    expiresInMinutes = 15,
                    user = new
                    {
                        userId,
                        fullName,
                        email,
                        role = "ADMIN",
                        organizationId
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
            _logger.LogError(ex, "Administrator MFA verification failed.");

            return StatusCode(StatusCodes.Status500InternalServerError, new
            {
                message = "An unexpected error occurred during MFA verification."
            });
        }
    }
}