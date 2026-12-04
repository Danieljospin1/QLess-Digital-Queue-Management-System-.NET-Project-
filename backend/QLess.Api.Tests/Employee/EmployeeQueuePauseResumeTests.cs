
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using QLess.Api.Data;
using QLess.Api.Tests.Infrastructure;
using System;
using System.Data;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.Tasks;

namespace QLess.Api.Tests.Employee;

public class EmployeeQueuePauseResumeTests
    : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public EmployeeQueuePauseResumeTests(
        CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task PauseQueue_WhenOpen_ChangesStatusToPaused()
    {
        var scenario = await CreateScenarioAsync();

        try
        {
            using var client = CreateAuthenticatedClient(scenario);

            int queueId = await StartQueueAsync(client);

            var response = await client.PatchAsync(
                "/api/employee/queue/pause",
                null);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            using var json = JsonDocument.Parse(
                await response.Content.ReadAsStringAsync());

            Assert.Equal(
                queueId,
                json.RootElement.GetProperty("queueId").GetInt32());

            Assert.Equal(
                "PAUSED",
                json.RootElement.GetProperty("queueStatus").GetString());

            Assert.Equal(
                "PAUSED",
                await GetQueueStatusAsync(queueId));
        }
        finally
        {
            await CleanupScenarioAsync(scenario);
        }
    }

    [Fact]
    public async Task ResumeQueue_WhenPaused_ChangesStatusToOpen()
    {
        var scenario = await CreateScenarioAsync();

        try
        {
            using var client = CreateAuthenticatedClient(scenario);

            int queueId = await StartQueueAsync(client);

            // First pause the queue.
            var pauseResponse = await client.PatchAsync(
                "/api/employee/queue/pause",
                null);

            Assert.Equal(HttpStatusCode.OK, pauseResponse.StatusCode);

            // Then resume it.
            var resumeResponse = await client.PatchAsync(
                "/api/employee/queue/resume",
                null);

            Assert.Equal(HttpStatusCode.OK, resumeResponse.StatusCode);

            using var json = JsonDocument.Parse(
                await resumeResponse.Content.ReadAsStringAsync());

            Assert.Equal(
                queueId,
                json.RootElement.GetProperty("queueId").GetInt32());

            Assert.Equal(
                "OPEN",
                json.RootElement.GetProperty("queueStatus").GetString());

            Assert.Equal(
                "OPEN",
                await GetQueueStatusAsync(queueId));
        }
        finally
        {
            await CleanupScenarioAsync(scenario);
        }
    }

    [Fact]
    public async Task PauseQueue_WhenAlreadyPaused_ReturnsConflict()
    {
        var scenario = await CreateScenarioAsync();

        try
        {
            using var client = CreateAuthenticatedClient(scenario);

            int queueId = await StartQueueAsync(client);

            var firstPause = await client.PatchAsync(
                "/api/employee/queue/pause",
                null);

            Assert.Equal(HttpStatusCode.OK, firstPause.StatusCode);

            // A second pause must not be accepted.
            var secondPause = await client.PatchAsync(
                "/api/employee/queue/pause",
                null);

            Assert.Equal(
                HttpStatusCode.Conflict,
                secondPause.StatusCode);

            // The original state must remain unchanged.
            Assert.Equal(
                "PAUSED",
                await GetQueueStatusAsync(queueId));
        }
        finally
        {
            await CleanupScenarioAsync(scenario);
        }
    }

    [Fact]
    public async Task ResumeQueue_WhenAlreadyOpen_ReturnsConflict()
    {
        var scenario = await CreateScenarioAsync();

        try
        {
            using var client = CreateAuthenticatedClient(scenario);

            int queueId = await StartQueueAsync(client);

            // The queue is already OPEN after StartQueue.
            var response = await client.PatchAsync(
                "/api/employee/queue/resume",
                null);

            Assert.Equal(
                HttpStatusCode.Conflict,
                response.StatusCode);

            Assert.Equal(
                "OPEN",
                await GetQueueStatusAsync(queueId));
        }
        finally
        {
            await CleanupScenarioAsync(scenario);
        }
    }

    [Fact]
    public async Task PauseAndResume_WhenNoQueueExists_ReturnNotFound()
    {
        var scenario = await CreateScenarioAsync();

        try
        {
            using var client = CreateAuthenticatedClient(scenario);

            // No queue has been created for this counter today.
            var pauseResponse = await client.PatchAsync(
                "/api/employee/queue/pause",
                null);

            var resumeResponse = await client.PatchAsync(
                "/api/employee/queue/resume",
                null);

            Assert.Equal(
                HttpStatusCode.NotFound,
                pauseResponse.StatusCode);

            Assert.Equal(
                HttpStatusCode.NotFound,
                resumeResponse.StatusCode);
        }
        finally
        {
            await CleanupScenarioAsync(scenario);
        }
    }

    private HttpClient CreateAuthenticatedClient(
        TestEmployeeScenario scenario)
    {
        var client = _factory.CreateClient();

        var configuration = _factory.Services
            .GetRequiredService<IConfiguration>();

        var key = Convert.FromBase64String(
            configuration["Jwt:Key"]!);

        var claims = new[]
        {
            new Claim("sub", scenario.EmployeeId.ToString()),
            new Claim("role", "EMPLOYEE"),
            new Claim(
                "organizationId",
                scenario.OrganizationId.ToString())
        };

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(key),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: configuration["Jwt:Issuer"],
            audience: configuration["Jwt:Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(10),
            signingCredentials: credentials);

        var tokenString = new JwtSecurityTokenHandler()
            .WriteToken(token);

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", tokenString);

        return client;
    }

    private async Task<int> StartQueueAsync(HttpClient client)
    {
        var response = await client.PostAsync(
            "/api/employee/queue/start",
            null);

        Assert.Equal(
            HttpStatusCode.Created,
            response.StatusCode);

        using var json = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        return json.RootElement
            .GetProperty("queueId")
            .GetInt32();
    }

    private async Task<string?> GetQueueStatusAsync(int queueId)
    {
        var factory = _factory.Services
            .GetRequiredService<DbConnectionFactory>();

        await using var connection = factory.CreateConnection();
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT QueueStatus
            FROM dbo.Queues
            WHERE QueueId = @QueueId;
            """,
            connection);

        command.Parameters.Add(
            "@QueueId",
            SqlDbType.Int).Value = queueId;

        var result = await command.ExecuteScalarAsync();

        return result == null || result == DBNull.Value
            ? null
            : Convert.ToString(result);
    }

    private async Task<TestEmployeeScenario> CreateScenarioAsync()
    {
        var factory = _factory.Services
            .GetRequiredService<DbConnectionFactory>();

        await using var connection = factory.CreateConnection();
        await connection.OpenAsync();

        var uniqueId = Guid.NewGuid().ToString("N");

        int organizationId = await InsertAndGetIdAsync(
            connection,
            """
            INSERT INTO dbo.Organizations
                (OrganizationName, Email)
            VALUES
                (@Name, @Email);

            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """,
            new SqlParameter("@Name", $"Test Organization {uniqueId}"),
            new SqlParameter("@Email", $"org-{uniqueId}@qless-test.local"));

        int branchId = await InsertAndGetIdAsync(
            connection,
            """
            INSERT INTO dbo.Branches
                (OrganizationId, BranchName)
            VALUES
                (@OrganizationId, @BranchName);

            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """,
            new SqlParameter("@OrganizationId", organizationId),
            new SqlParameter("@BranchName", $"Test Branch {uniqueId}"));

        int serviceId = await InsertAndGetIdAsync(
            connection,
            """
            INSERT INTO dbo.Services
                (ServiceName, EstimatedDuration, OrganizationId)
            VALUES
                (@ServiceName, 10, @OrganizationId);

            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """,
            new SqlParameter("@ServiceName", $"Test Service {uniqueId}"),
            new SqlParameter("@OrganizationId", organizationId));

        int adminId = await InsertAndGetIdAsync(
            connection,
            """
            INSERT INTO dbo.Users
                (FullName, Email, PasswordHash, Role, OrganizationId)
            VALUES
                (@FullName, @Email, @PasswordHash, 'ADMIN', @OrganizationId);

            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """,
            new SqlParameter("@FullName", "Test Administrator"),
            new SqlParameter("@Email", $"admin-{uniqueId}@qless-test.local"),
            new SqlParameter("@PasswordHash", "test-only-password-hash"),
            new SqlParameter("@OrganizationId", organizationId));

        int employeeId = await InsertAndGetIdAsync(
            connection,
            """
            INSERT INTO dbo.Users
                (FullName, Email, PasswordHash, Role,
                 OrganizationId, BranchId)
            VALUES
                (@FullName, @Email, @PasswordHash, 'EMPLOYEE',
                 @OrganizationId, @BranchId);

            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """,
            new SqlParameter("@FullName", "Test Employee"),
            new SqlParameter("@Email", $"employee-{uniqueId}@qless-test.local"),
            new SqlParameter("@PasswordHash", "test-only-password-hash"),
            new SqlParameter("@OrganizationId", organizationId),
            new SqlParameter("@BranchId", branchId));

        await ExecuteAsync(
            connection,
            """
            INSERT INTO dbo.EmployeeServices
                (EmployeeUserId, ServiceId, OrganizationId,
                 BranchId, AssignedByUserId)
            VALUES
                (@EmployeeId, @ServiceId, @OrganizationId,
                 @BranchId, @AdminId);
            """,
            new SqlParameter("@EmployeeId", employeeId),
            new SqlParameter("@ServiceId", serviceId),
            new SqlParameter("@OrganizationId", organizationId),
            new SqlParameter("@BranchId", branchId),
            new SqlParameter("@AdminId", adminId));

        int counterId = await InsertAndGetIdAsync(
            connection,
            """
            INSERT INTO dbo.Counters
                (CounterName, CounterNumber, ServiceId,
                 BranchId, AssignedStaffId)
            VALUES
                ('Test Counter', 1, @ServiceId,
                 @BranchId, @EmployeeId);

            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """,
            new SqlParameter("@ServiceId", serviceId),
            new SqlParameter("@BranchId", branchId),
            new SqlParameter("@EmployeeId", employeeId));

        return new TestEmployeeScenario(
            organizationId,
            branchId,
            serviceId,
            adminId,
            employeeId,
            counterId);
    }

    private async Task CleanupScenarioAsync(
        TestEmployeeScenario scenario)
    {
        var factory = _factory.Services
            .GetRequiredService<DbConnectionFactory>();

        await using var connection = factory.CreateConnection();
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            DELETE FROM dbo.Queues
            WHERE CounterId = @CounterId;

            DELETE FROM dbo.Counters
            WHERE CounterId = @CounterId;

            DELETE FROM dbo.EmployeeServices
            WHERE EmployeeUserId = @EmployeeId;

            DELETE FROM dbo.Users
            WHERE UserId IN (@EmployeeId, @AdminId);

            DELETE FROM dbo.Services
            WHERE ServiceId = @ServiceId;

            DELETE FROM dbo.Branches
            WHERE BranchId = @BranchId;

            DELETE FROM dbo.Organizations
            WHERE OrganizationId = @OrganizationId;
            """,
            connection);

        command.Parameters.AddWithValue(
            "@CounterId", scenario.CounterId);

        command.Parameters.AddWithValue(
            "@EmployeeId", scenario.EmployeeId);

        command.Parameters.AddWithValue(
            "@AdminId", scenario.AdminId);

        command.Parameters.AddWithValue(
            "@ServiceId", scenario.ServiceId);

        command.Parameters.AddWithValue(
            "@BranchId", scenario.BranchId);

        command.Parameters.AddWithValue(
            "@OrganizationId", scenario.OrganizationId);

        await command.ExecuteNonQueryAsync();
    }

    private static async Task<int> InsertAndGetIdAsync(
        SqlConnection connection,
        string sql,
        params SqlParameter[] parameters)
    {
        await using var command = new SqlCommand(sql, connection);

        command.Parameters.AddRange(parameters);

        var result = await command.ExecuteScalarAsync();

        return Convert.ToInt32(result);
    }

    private static async Task ExecuteAsync(
        SqlConnection connection,
        string sql,
        params SqlParameter[] parameters)
    {
        await using var command = new SqlCommand(sql, connection);

        command.Parameters.AddRange(parameters);

        await command.ExecuteNonQueryAsync();
    }

    private sealed record TestEmployeeScenario(
        int OrganizationId,
        int BranchId,
        int ServiceId,
        int AdminId,
        int EmployeeId,
        int CounterId);
}
