using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using OtpNet;
using QLess.Api.Data;
using QLess.Api.DTOs.Auth;
using QLess.Api.Services;

namespace QLess.Api.Controllers;

[ApiController]
[Route("api/auth/mfa")]
public class MfaController : ControllerBase
{
    private const string Issuer = "QLess";

    private readonly DbConnectionFactory _dbFactory;
    private readonly IDataProtector _protector;
    private readonly ILogger<MfaController> _logger;

    public MfaController(
        DbConnectionFactory dbFactory,
        IDataProtectionProvider protectionProvider,
        ILogger<MfaController> logger)
    {
        _dbFactory = dbFactory;
        _protector = protectionProvider.CreateProtector(
            "QLess.MFA.TOTP.v1");
        _logger = logger;
    }

    [HttpPost("enroll")]
    public async Task<IActionResult> Enroll(
        [FromBody] MfaEnrollmentRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.EnrollmentToken))
            return Unauthorized(new { message = "Invalid or expired enrollment token." });

        var tokenHash =
            MfaEnrollmentTokenService.HashToken(request.EnrollmentToken);

        await using var connection = _dbFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        const string findSessionSql = """
            SELECT
                s.UserId,
                s.ExpiresAt,
                u.Email,
                u.MfaEnabled,
                u.PendingTotpSecretEncrypted
            FROM dbo.MfaEnrollmentSessions s
            INNER JOIN dbo.Users u ON u.UserId = s.UserId
            WHERE s.TokenHash = @TokenHash
              AND s.ConsumedAt IS NULL
              AND s.ExpiresAt > SYSUTCDATETIME()
              AND u.Role = 'ADMIN';
            """;

        int userId;
        string email;

        await using (var command = new SqlCommand(findSessionSql, connection))
        {
            command.Parameters.Add("@TokenHash", System.Data.SqlDbType.Binary, 32)
                .Value = tokenHash;

            await using var reader =
                await command.ExecuteReaderAsync(cancellationToken);

            if (!await reader.ReadAsync(cancellationToken))
                return Unauthorized(new { message = "Invalid or expired enrollment token." });

            if (reader.GetBoolean(reader.GetOrdinal("MfaEnabled")))
                return Conflict(new { message = "MFA is already enabled." });

            if (!reader.IsDBNull(reader.GetOrdinal("PendingTotpSecretEncrypted")))
                return Conflict(new { message = "Enrollment has already been started. Verify the code or wait for the session to expire." });

            userId = reader.GetInt32(reader.GetOrdinal("UserId"));
            email = reader.GetString(reader.GetOrdinal("Email"));
        }

        // Generate a new 160-bit TOTP secret and encrypt it before storage.
        var secretBytes = KeyGeneration.GenerateRandomKey(20);
        var secretBase32 = Base32Encoding.ToString(secretBytes);
        var encryptedSecret = _protector.Protect(secretBase32);

        const string savePendingSql = """
            UPDATE dbo.Users
            SET PendingTotpSecretEncrypted = @Secret,
                MfaEnrollmentExpiresAt =
                    DATEADD(MINUTE, 10, SYSUTCDATETIME())
            WHERE UserId = @UserId
              AND MfaEnabled = 0
              AND PendingTotpSecretEncrypted IS NULL;
            """;

        await using (var command = new SqlCommand(savePendingSql, connection))
        {
            command.Parameters.Add("@Secret", System.Data.SqlDbType.NVarChar, 512)
                .Value = encryptedSecret;
            command.Parameters.AddWithValue("@UserId", userId);

            var affected = await command.ExecuteNonQueryAsync(cancellationToken);

            if (affected != 1)
                return Conflict(new { message = "Enrollment could not be started." });
        }

        var label = Uri.EscapeDataString($"{Issuer}:{email}");
        var issuer = Uri.EscapeDataString(Issuer);

        var otpauthUri =
            $"otpauth://totp/{label}?secret={secretBase32}" +
            $"&issuer={issuer}&digits=6&period=30";

        // The secret and URI are sensitive. Never log this response.
        return Ok(new
        {
            message = "Scan the QR code with your authenticator app, then verify a code.",
            otpauthUri,
            manualEntryKey = secretBase32,
            expiresInSeconds = 600
        });
    }

    [HttpPost("verify-enrollment")]
    public async Task<IActionResult> VerifyEnrollment(
        [FromBody] MfaEnrollmentVerificationRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.EnrollmentToken))
            return Unauthorized(new { message = "Invalid or expired enrollment token." });

        var tokenHash =
            MfaEnrollmentTokenService.HashToken(request.EnrollmentToken);

        await using var connection = _dbFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var transaction = connection.BeginTransaction();

        try
        {
            const string findSql = """
                SELECT
                    s.SessionId,
                    s.UserId,
                    u.PendingTotpSecretEncrypted
                FROM dbo.MfaEnrollmentSessions s
                    WITH (UPDLOCK, HOLDLOCK)
                INNER JOIN dbo.Users u
                    WITH (UPDLOCK, HOLDLOCK)
                    ON u.UserId = s.UserId
                WHERE s.TokenHash = @TokenHash
                  AND s.ConsumedAt IS NULL
                  AND s.ExpiresAt > SYSUTCDATETIME()
                  AND u.MfaEnrollmentExpiresAt > SYSUTCDATETIME()
                  AND u.MfaEnabled = 0
                  AND u.Role = 'ADMIN';
                """;

            Guid sessionId;
            int userId;
            string encryptedSecret;

            await using (var command =
                new SqlCommand(findSql, connection, transaction))
            {
                command.Parameters.Add("@TokenHash", System.Data.SqlDbType.Binary, 32)
                    .Value = tokenHash;

                await using var reader =
                    await command.ExecuteReaderAsync(cancellationToken);

                if (!await reader.ReadAsync(cancellationToken))
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return Unauthorized(new { message = "Invalid or expired enrollment session." });
                }

                sessionId = reader.GetGuid(reader.GetOrdinal("SessionId"));
                userId = reader.GetInt32(reader.GetOrdinal("UserId"));

                if (reader.IsDBNull(reader.GetOrdinal("PendingTotpSecretEncrypted")))
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return Conflict(new { message = "MFA enrollment has not been started." });
                }

                encryptedSecret =
                    reader.GetString(reader.GetOrdinal("PendingTotpSecretEncrypted"));
            }

            string secretBase32;

            try
            {
                secretBase32 = _protector.Unprotect(encryptedSecret);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unable to decrypt pending TOTP secret.");
                await transaction.RollbackAsync(cancellationToken);
                return StatusCode(500, new { message = "Could not verify MFA enrollment." });
            }

            var totp = new Totp(Base32Encoding.ToBytes(secretBase32));

            var isValid = totp.VerifyTotp(
                request.Code,
                out _,
                VerificationWindow.RfcSpecifiedNetworkDelay);

            if (!isValid)
            {
                await transaction.RollbackAsync(cancellationToken);
                return BadRequest(new { message = "Invalid authenticator code." });
            }

            const string enableMfaSql = """
                UPDATE dbo.Users
                SET MfaEnabled = 1,
                    TotpSecretEncrypted = PendingTotpSecretEncrypted,
                    PendingTotpSecretEncrypted = NULL,
                    MfaEnabledAt = SYSUTCDATETIME(),
                    MfaEnrollmentExpiresAt = NULL
                WHERE UserId = @UserId
                  AND MfaEnabled = 0;
                """;

            await using (var command =
                new SqlCommand(enableMfaSql, connection, transaction))
            {
                command.Parameters.AddWithValue("@UserId", userId);

                if (await command.ExecuteNonQueryAsync(cancellationToken) != 1)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return Conflict(new { message = "MFA could not be enabled." });
                }
            }

            const string consumeSql = """
                UPDATE dbo.MfaEnrollmentSessions
                SET ConsumedAt = SYSUTCDATETIME()
                WHERE SessionId = @SessionId
                  AND ConsumedAt IS NULL;
                """;

            await using (var command =
                new SqlCommand(consumeSql, connection, transaction))
            {
                command.Parameters.AddWithValue("@SessionId", sessionId);
                await command.ExecuteNonQueryAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);

            return Ok(new
            {
                message = "Authenticator app successfully enrolled.",
                mfaEnabled = true
            });
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(cancellationToken);
            _logger.LogError(ex, "MFA enrollment verification failed.");

            return StatusCode(500, new
            {
                message = "An unexpected error occurred during MFA enrollment."
            });
        }
    }
}