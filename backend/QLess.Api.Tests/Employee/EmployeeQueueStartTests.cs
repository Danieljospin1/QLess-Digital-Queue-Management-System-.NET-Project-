
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using QLess.Api.Data;
using QLess.Api.Tests.Infrastructure;
using System;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.Tasks;

namespace QLess.Api.Tests.Employee;

public class EmployeeQueueStartTests
    : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public EmployeeQueueStartTests(
        CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task StartQueue_CreatesOpenQueueForAssignedCounter()
    {
        var scenario = await CreateScenarioAsync();

        try
        {
            using var client = CreateAuthenticatedClient(
                scenario.EmployeeId,
                scenario.OrganizationId);

            var expectedDate = GetOrganizationLocalDate();

            var response = await client.PostAsync(
                "/api/employee/queue/start",
                null);

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);

            using var json = JsonDocument.Parse(
                await response.Content.ReadAsStringAsync());

            var root = json.RootElement;

            var queueId = root.GetProperty("queueId").GetInt32();

            Assert.True(queueId > 0);

            Assert.Equal(
                scenario.CounterId,
                root.GetProperty("counterId").GetInt32());

            Assert.Equal(
                scenario.ServiceId,
                root.GetProperty("serviceId").GetInt32());

            Assert.Equal(
                "OPEN",
                root.GetProperty("queueStatus").GetString());

            Assert.False(
                root.GetProperty("alreadyExisted").GetBoolean());

            Assert.Equal(
                expectedDate,
                root.GetProperty("queueDate").GetDateTime().Date);

            Assert.Equal(
                1,
                await GetQueueCountAsync(
                    scenario.CounterId,
                    expectedDate));
        }
        finally
        {
            await CleanupScenarioAsync(scenario);
        }
    }

    [Fact]
    public async Task StartQueue_WhenQueueAlreadyExists_ReturnsExistingQueue()
    {
        var scenario = await CreateScenarioAsync();

        try
        {
            using var client = CreateAuthenticatedClient(
                scenario.EmployeeId,
                scenario.OrganizationId);

            // First request creates the queue.
            var firstResponse = await client.PostAsync(
                "/api/employee/queue/start",
                null);

            Assert.Equal(
                HttpStatusCode.Created,
                firstResponse.StatusCode);

            using var firstJson = JsonDocument.Parse(
                await firstResponse.Content.ReadAsStringAsync());

            int firstQueueId = firstJson.RootElement
                .GetProperty("queueId")
                .GetInt32();

            // Second request must return the existing queue.
            var secondResponse = await client.PostAsync(
                "/api/employee/queue/start",
                null);

            Assert.Equal(
                HttpStatusCode.OK,
                secondResponse.StatusCode);

            using var secondJson = JsonDocument.Parse(
                await secondResponse.Content.ReadAsStringAsync());

            var secondRoot = secondJson.RootElement;

            int secondQueueId = secondRoot
                .GetProperty("queueId")
                .GetInt32();

            Assert.Equal(firstQueueId, secondQueueId);

            Assert.True(
                secondRoot.GetProperty("alreadyExisted").GetBoolean());

            Assert.Equal(
                "OPEN",
                secondRoot.GetProperty("queueStatus").GetString());

            var queueDate = secondRoot
                .GetProperty("queueDate")
                .GetDateTime()
                .Date;

            Assert.Equal(
                1,
                await GetQueueCountAsync(
                    scenario.CounterId,
                    queueDate));
        }
        finally
        {
            await CleanupScenarioAsync(scenario);
        }
    }

    [Fact]
    public async Task StartQueue_WithoutAssignedCounter_ReturnsConflict()
    {
        var scenario = await CreateScenarioAsync(
            assignCounter: false);

        try
        {
            using var client = CreateAuthenticatedClient(
                scenario.EmployeeId,
                scenario.OrganizationId);

            var response = await client.PostAsync(
                "/api/employee/queue/start",
                null);

            Assert.Equal(
                HttpStatusCode.Conflict,
                response.StatusCode);
        }
        finally
        {
            await CleanupScenarioAsync(scenario);
        }
    }

    [Fact]
    public async Task StartQueue_WithoutEmployeeServiceAssignment_ReturnsConflict()
    {
        var scenario = await CreateScenarioAsync(
            assignCounter: true,
            assignEmployeeService: false);

        try
        {
            using var client = CreateAuthenticatedClient(
                scenario.EmployeeId,
                scenario.OrganizationId);

            var response = await client.PostAsync(
                "/api/employee/queue/start",
                null);

            Assert.Equal(
                HttpStatusCode.Conflict,
                response.StatusCode);

            Assert.Equal(
                0,
                await GetQueueCountAsync(
                    scenario.CounterId,
                    GetOrganizationLocalDate()));
        }
        finally
        {
            await CleanupScenarioAsync(scenario);
        }
    }

    private HttpClient CreateAuthenticatedClient(
        int employeeId,
        int organizationId)
    {
        var client = _factory.CreateClient();

        var configuration = _factory.Services
            .GetRequiredService<IConfiguration>();

        var key = Convert.FromBase64String(
            configuration["Jwt:Key"]!);

        var claims = new[]
{
    new Claim(
        ClaimTypes.NameIdentifier,
        employeeId.ToString()),

    new Claim("role", "EMPLOYEE"),

    new Claim(
        "organizationId",
        organizationId.ToString())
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

    private async Task<TestEmployeeScenario> CreateScenarioAsync(
        bool assignCounter = true,
        bool assignEmployeeService = true)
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

        if (assignEmployeeService)
        {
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
        }

        int? counterId = null;

        if (assignCounter)
        {
            counterId = await InsertAndGetIdAsync(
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
        }

        return new TestEmployeeScenario(
            organizationId,
            branchId,
            serviceId,
            adminId,
            employeeId,
            counterId);
    }

    private async Task<int> GetQueueCountAsync(
        int? counterId,
        DateTime queueDate)
    {
        var factory = _factory.Services
            .GetRequiredService<DbConnectionFactory>();

        await using var connection = factory.CreateConnection();
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            SELECT COUNT(*)
            FROM dbo.Queues
            WHERE CounterId = @CounterId
              AND QueueDate = @QueueDate;
            """,
            connection);

        command.Parameters.AddWithValue(
            "@CounterId",
            counterId.HasValue ? counterId.Value : DBNull.Value);

        command.Parameters.AddWithValue(
            "@QueueDate",
            queueDate.Date);

        return Convert.ToInt32(
            await command.ExecuteScalarAsync());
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
            DELETE q
            FROM dbo.Queues q
            INNER JOIN dbo.Counters c
                ON c.CounterId = q.CounterId
            WHERE c.AssignedStaffId = @EmployeeId;

            DELETE FROM dbo.Counters
            WHERE AssignedStaffId = @EmployeeId;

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

    private static DateTime GetOrganizationLocalDate()
    {
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(
            "Africa/Kigali");

        return TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.UtcNow,
            timeZone).Date;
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
        int? CounterId);
}
