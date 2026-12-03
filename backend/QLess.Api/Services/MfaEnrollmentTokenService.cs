using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.SqlClient;

namespace QLess.Api.Services;

public sealed class MfaEnrollmentTokenService
{
    public static string GenerateToken()
    {
        return Convert.ToBase64String(
                RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    public static byte[] HashToken(string token)
    {
        return SHA256.HashData(
            Encoding.UTF8.GetBytes(token));
    }

    public async Task CreateSessionAsync(
    SqlConnection connection,
    SqlTransaction transaction,
    int userId,
    string token,
    CancellationToken cancellationToken,
    int expirationMinutes = 10)
    {
        const string sql = """
        INSERT INTO dbo.MfaEnrollmentSessions
            (SessionId, UserId, TokenHash, ExpiresAt)
        VALUES
            (@SessionId, @UserId, @TokenHash,
             DATEADD(MINUTE, @ExpirationMinutes, SYSUTCDATETIME()));
        """;

        await using var command =
            new SqlCommand(sql, connection, transaction);

        command.Parameters.AddWithValue(
            "@SessionId", Guid.NewGuid());

        command.Parameters.AddWithValue(
            "@UserId", userId);

        command.Parameters.Add(
            "@TokenHash", System.Data.SqlDbType.Binary, 32)
            .Value = HashToken(token);

        command.Parameters.AddWithValue(
            "@ExpirationMinutes", expirationMinutes);

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    // Creates the separate token issued after an employee
    // successfully authenticates with their temporary password.
    public async Task CreateOnboardingSessionAsync(
        SqlConnection connection,
        int userId,
        string token,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO dbo.EmployeeOnboardingSessions
                (SessionId, UserId, TokenHash, ExpiresAt)
            VALUES
                (@SessionId, @UserId, @TokenHash,
                 DATEADD(MINUTE, 10, SYSUTCDATETIME()));
            """;

        await using var command =
            new SqlCommand(sql, connection);

        command.Parameters.AddWithValue(
            "@SessionId", Guid.NewGuid());

        command.Parameters.AddWithValue(
            "@UserId", userId);

        command.Parameters.Add(
            "@TokenHash", System.Data.SqlDbType.Binary, 32)
            .Value = HashToken(token);

        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}