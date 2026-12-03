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
        {
            return Unauthorized(new
            {
                message = "Invalid or expired enrollment token."
            });
        }

        bool isEmployee =
            !string.IsNullOrWhiteSpace(request.OnboardingToken);

        var enrollmentHash =
            MfaEnrollmentTokenService.HashToken(
                request.EnrollmentToken);

        byte[]? onboardingHash = isEmployee
            ? MfaEnrollmentTokenService.HashToken(
                request.OnboardingToken!)
            : null;

        await using var connection =
            _dbFactory.CreateConnection();

        await connection.OpenAsync(cancellationToken);

        await using var transaction =
            (SqlTransaction)await connection.BeginTransactionAsync(
                cancellationToken);

        try
        {
            string findSessionSql;

            if (isEmployee)
            {
                findSessionSql = """
                    SELECT
                        s.UserId,
                        u.Email,
                        u.MfaEnabled,
                        u.PendingTotpSecretEncrypted
                    FROM dbo.MfaEnrollmentSessions s
                        WITH (UPDLOCK, HOLDLOCK)
                    INNER JOIN dbo.EmployeeOnboardingSessions o
                        WITH (UPDLOCK, HOLDLOCK)
                        ON o.UserId = s.UserId
                    INNER JOIN dbo.Users u
                        WITH (UPDLOCK, HOLDLOCK)
                        ON u.UserId = s.UserId
                    WHERE s.TokenHash = @EnrollmentHash
                      AND s.ConsumedAt IS NULL
                      AND s.ExpiresAt > SYSUTCDATETIME()
                      AND o.TokenHash = @OnboardingHash
                      AND o.ConsumedAt IS NULL
                      AND o.ExpiresAt > SYSUTCDATETIME()
                      AND u.Role = 'EMPLOYEE'
                      AND u.IsActive = 1;
                    """;
            }
            else
            {
                findSessionSql = """
                    SELECT
                        s.UserId,
                        u.Email,
                        u.MfaEnabled,
                        u.PendingTotpSecretEncrypted
                    FROM dbo.MfaEnrollmentSessions s
                        WITH (UPDLOCK, HOLDLOCK)
                    INNER JOIN dbo.Users u
                        WITH (UPDLOCK, HOLDLOCK)
                        ON u.UserId = s.UserId
                    WHERE s.TokenHash = @EnrollmentHash
                      AND s.ConsumedAt IS NULL
                      AND s.ExpiresAt > SYSUTCDATETIME()
                      AND u.Role = 'ADMIN'
                      AND u.IsActive = 1;
                    """;
            }

            int userId;
            string email;

            await using (var command = new SqlCommand(
                findSessionSql,
                connection,
                transaction))
            {
                command.Parameters.Add(
                    "@EnrollmentHash",
                    System.Data.SqlDbType.Binary,
                    32).Value = enrollmentHash;

                if (isEmployee)
                {
                    command.Parameters.Add(
                        "@OnboardingHash",
                        System.Data.SqlDbType.Binary,
                        32).Value = onboardingHash!;
                }

                await using var reader =
                    await command.ExecuteReaderAsync(
                        cancellationToken);

                if (!await reader.ReadAsync(cancellationToken))
                {
                    await transaction.RollbackAsync(
                        cancellationToken);

                    return Unauthorized(new
                    {
                        message =
                            "Invalid or expired enrollment credentials."
                    });
                }

                userId = reader.GetInt32(
                    reader.GetOrdinal("UserId"));

                email = reader.GetString(
                    reader.GetOrdinal("Email"));

                if (reader.GetBoolean(
                    reader.GetOrdinal("MfaEnabled")))
                {
                    await reader.DisposeAsync();

                    await transaction.RollbackAsync(
                        cancellationToken);

                    return Conflict(new
                    {
                        message = "MFA is already enabled."
                    });
                }

                if (!reader.IsDBNull(
                    reader.GetOrdinal(
                        "PendingTotpSecretEncrypted")))
                {
                    await reader.DisposeAsync();

                    await transaction.RollbackAsync(
                        cancellationToken);

                    return Conflict(new
                    {
                        message =
                            "Enrollment has already been started. Verify the code or wait for the enrollment to expire."
                    });
                }
            }

            // Generate a new 160-bit TOTP secret.
            var secretBytes = KeyGeneration.GenerateRandomKey(20);

            var secretBase32 =
                Base32Encoding.ToString(secretBytes);

            var encryptedSecret =
                _protector.Protect(secretBase32);

            const string savePendingSql = """
                UPDATE dbo.Users
                SET PendingTotpSecretEncrypted = @Secret,
                    MfaEnrollmentExpiresAt =
                        DATEADD(MINUTE, 10, SYSUTCDATETIME())
                WHERE UserId = @UserId
                  AND MfaEnabled = 0
                  AND IsActive = 1
                  AND PendingTotpSecretEncrypted IS NULL;
                """;

            await using (var command = new SqlCommand(
                savePendingSql,
                connection,
                transaction))
            {
                command.Parameters.Add(
                    "@Secret",
                    System.Data.SqlDbType.NVarChar,
                    512).Value = encryptedSecret;

                command.Parameters.AddWithValue(
                    "@UserId", userId);

                var affected =
                    await command.ExecuteNonQueryAsync(
                        cancellationToken);

                if (affected != 1)
                {
                    await transaction.RollbackAsync(
                        cancellationToken);

                    return Conflict(new
                    {
                        message =
                            "Enrollment could not be started."
                    });
                }
            }

            await transaction.CommitAsync(cancellationToken);

            var label = Uri.EscapeDataString(
                $"{Issuer}:{email}");

            var issuer = Uri.EscapeDataString(Issuer);

            var otpauthUri =
                $"otpauth://totp/{label}?secret={secretBase32}" +
                $"&issuer={issuer}&digits=6&period=30";

            // Never log the secret or the otpauth URI.
            return Ok(new
            {
                message =
                    "Scan the QR code with your authenticator app, then verify a code.",
                otpauthUri,
                manualEntryKey = secretBase32,
                expiresInSeconds = 600
            });
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(
                CancellationToken.None);

            _logger.LogError(
                ex, "MFA enrollment could not be started.");

            return StatusCode(500, new
            {
                message =
                    "An unexpected error occurred during MFA enrollment."
            });
        }
    }

    [HttpPost("verify-enrollment")]
    public async Task<IActionResult> VerifyEnrollment(
        [FromBody] MfaEnrollmentVerificationRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.EnrollmentToken))
        {
            return Unauthorized(new
            {
                message = "Invalid or expired enrollment token."
            });
        }

        bool isEmployee =
            !string.IsNullOrWhiteSpace(request.OnboardingToken);

        var enrollmentHash =
            MfaEnrollmentTokenService.HashToken(
                request.EnrollmentToken);

        byte[]? onboardingHash = isEmployee
            ? MfaEnrollmentTokenService.HashToken(
                request.OnboardingToken!)
            : null;

        await using var connection =
            _dbFactory.CreateConnection();

        await connection.OpenAsync(cancellationToken);

        await using var transaction =
            (SqlTransaction)await connection.BeginTransactionAsync(
                cancellationToken);

        try
        {
            string findSql;

            if (isEmployee)
            {
                findSql = """
                    SELECT
                        s.SessionId,
                        o.SessionId AS OnboardingSessionId,
                        s.UserId,
                        u.PendingTotpSecretEncrypted
                    FROM dbo.MfaEnrollmentSessions s
                        WITH (UPDLOCK, HOLDLOCK)
                    INNER JOIN dbo.EmployeeOnboardingSessions o
                        WITH (UPDLOCK, HOLDLOCK)
                        ON o.UserId = s.UserId
                    INNER JOIN dbo.Users u
                        WITH (UPDLOCK, HOLDLOCK)
                        ON u.UserId = s.UserId
                    WHERE s.TokenHash = @EnrollmentHash
                      AND s.ConsumedAt IS NULL
                      AND s.ExpiresAt > SYSUTCDATETIME()
                      AND o.TokenHash = @OnboardingHash
                      AND o.ConsumedAt IS NULL
                      AND o.ExpiresAt > SYSUTCDATETIME()
                      AND u.MfaEnrollmentExpiresAt > SYSUTCDATETIME()
                      AND u.MfaEnabled = 0
                      AND u.IsActive = 1
                      AND u.Role = 'EMPLOYEE';
                    """;
            }
            else
            {
                findSql = """
                    SELECT
                        s.SessionId,
                        s.UserId,
                        u.PendingTotpSecretEncrypted
                    FROM dbo.MfaEnrollmentSessions s
                        WITH (UPDLOCK, HOLDLOCK)
                    INNER JOIN dbo.Users u
                        WITH (UPDLOCK, HOLDLOCK)
                        ON u.UserId = s.UserId
                    WHERE s.TokenHash = @EnrollmentHash
                      AND s.ConsumedAt IS NULL
                      AND s.ExpiresAt > SYSUTCDATETIME()
                      AND u.MfaEnrollmentExpiresAt > SYSUTCDATETIME()
                      AND u.MfaEnabled = 0
                      AND u.IsActive = 1
                      AND u.Role = 'ADMIN';
                    """;
            }

            Guid enrollmentSessionId;
            Guid? onboardingSessionId = null;
            int userId;
            string encryptedSecret;

            await using (var command = new SqlCommand(
                findSql,
                connection,
                transaction))
            {
                command.Parameters.Add(
                    "@EnrollmentHash",
                    System.Data.SqlDbType.Binary,
                    32).Value = enrollmentHash;

                if (isEmployee)
                {
                    command.Parameters.Add(
                        "@OnboardingHash",
                        System.Data.SqlDbType.Binary,
                        32).Value = onboardingHash!;
                }

                await using var reader =
                    await command.ExecuteReaderAsync(
                        cancellationToken);

                if (!await reader.ReadAsync(cancellationToken))
                {
                    await reader.DisposeAsync();

                    await transaction.RollbackAsync(
                        cancellationToken);

                    return Unauthorized(new
                    {
                        message =
                            "Invalid or expired enrollment session."
                    });
                }

                enrollmentSessionId = reader.GetGuid(
                    reader.GetOrdinal("SessionId"));

                if (isEmployee)
                {
                    onboardingSessionId = reader.GetGuid(
                        reader.GetOrdinal("OnboardingSessionId"));
                }

                userId = reader.GetInt32(
                    reader.GetOrdinal("UserId"));

                int secretOrdinal =
                    reader.GetOrdinal(
                        "PendingTotpSecretEncrypted");

                if (reader.IsDBNull(secretOrdinal))
                {
                    await reader.DisposeAsync();

                    await transaction.RollbackAsync(
                        cancellationToken);

                    return Conflict(new
                    {
                        message =
                            "MFA enrollment has not been started."
                    });
                }

                encryptedSecret = reader.GetString(secretOrdinal);
            }

            string secretBase32;

            try
            {
                secretBase32 =
                    _protector.Unprotect(encryptedSecret);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex, "Unable to decrypt pending TOTP secret.");

                await transaction.RollbackAsync(
                    cancellationToken);

                return StatusCode(500, new
                {
                    message =
                        "Could not verify MFA enrollment."
                });
            }

            var totp = new Totp(
                Base32Encoding.ToBytes(secretBase32));

            var isValid = totp.VerifyTotp(
                request.Code,
                out _,
                VerificationWindow.RfcSpecifiedNetworkDelay);

            if (!isValid)
            {
                await transaction.RollbackAsync(
                    cancellationToken);

                return BadRequest(new
                {
                    message = "Invalid authenticator code."
                });
            }

            const string enableMfaSql = """
                UPDATE dbo.Users
                SET MfaEnabled = 1,
                    TotpSecretEncrypted =
                        PendingTotpSecretEncrypted,
                    PendingTotpSecretEncrypted = NULL,
                    MfaEnabledAt = SYSUTCDATETIME(),
                    MfaEnrollmentExpiresAt = NULL
                WHERE UserId = @UserId
                  AND MfaEnabled = 0
                  AND IsActive = 1;
                """;

            await using (var command = new SqlCommand(
                enableMfaSql,
                connection,
                transaction))
            {
                command.Parameters.AddWithValue(
                    "@UserId", userId);

                if (await command.ExecuteNonQueryAsync(
                    cancellationToken) != 1)
                {
                    await transaction.RollbackAsync(
                        cancellationToken);

                    return Conflict(new
                    {
                        message = "MFA could not be enabled."
                    });
                }
            }

            const string consumeEnrollmentSql = """
                UPDATE dbo.MfaEnrollmentSessions
                SET ConsumedAt = SYSUTCDATETIME()
                WHERE SessionId = @SessionId
                  AND ConsumedAt IS NULL;
                """;

            await using (var command = new SqlCommand(
                consumeEnrollmentSql,
                connection,
                transaction))
            {
                command.Parameters.AddWithValue(
                    "@SessionId", enrollmentSessionId);

                if (await command.ExecuteNonQueryAsync(
                    cancellationToken) != 1)
                {
                    await transaction.RollbackAsync(
                        cancellationToken);

                    return Conflict(new
                    {
                        message =
                            "Enrollment session has already been used."
                    });
                }
            }

            // Employee onboarding requires consuming the second
            // token in the same transaction.
            if (isEmployee && onboardingSessionId.HasValue)
            {
                const string consumeOnboardingSql = """
                    UPDATE dbo.EmployeeOnboardingSessions
                    SET ConsumedAt = SYSUTCDATETIME()
                    WHERE SessionId = @SessionId
                      AND ConsumedAt IS NULL;
                    """;

                await using var command = new SqlCommand(
                    consumeOnboardingSql,
                    connection,
                    transaction);

                command.Parameters.AddWithValue(
                    "@SessionId", onboardingSessionId.Value);

                if (await command.ExecuteNonQueryAsync(
                    cancellationToken) != 1)
                {
                    await transaction.RollbackAsync(
                        cancellationToken);

                    return Conflict(new
                    {
                        message =
                            "Employee onboarding session has already been used."
                    });
                }
            }

            await transaction.CommitAsync(cancellationToken);

            return Ok(new
            {
                message =
                    "Authenticator app successfully enrolled.",
                mfaEnabled = true
            });
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(
                CancellationToken.None);

            _logger.LogError(
                ex, "MFA enrollment verification failed.");

            return StatusCode(500, new
            {
                message =
                    "An unexpected error occurred during MFA enrollment."
            });
        }
    }
}