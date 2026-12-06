using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using QLess.Api.Data;
using QLess.Api.DTOs.Employee;
using QLess.Api.Tests.Infrastructure;
using System;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.Tasks;

namespace QLess.Api.Tests.Employee;

public class EmployeeDashboardTests
    : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public EmployeeDashboardTests(
        CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Dashboard_ReturnsEmployeeIdentityAndAssignedCounter()
    {
        var scenario = await CreateScenarioAsync(
            assignCounter: true);

        try
        {
            using var client = _factory.CreateClient();

            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                "/api/employee/dashboard");

            request.Headers.Authorization =
                new AuthenticationHeaderValue(
                    "Bearer",
                    CreateEmployeeToken(
                        scenario.EmployeeId,
                        scenario.OrganizationId));

            var response = await client.SendAsync(request);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var json = await response.Content.ReadAsStringAsync();

            var dashboard =
                JsonSerializer.Deserialize<EmployeeDashboardResponse>(
                    json,
                    new JsonSerializerOptions(
                        JsonSerializerDefaults.Web));

            Assert.NotNull(dashboard);

            // Employee identity
            Assert.Equal(
                scenario.EmployeeId,
                dashboard.UserId);

            Assert.Equal(
                scenario.EmployeeEmail,
                dashboard.Email);

            // Branch assignment
            Assert.Equal(
                scenario.BranchId,
                dashboard.BranchId);

            // Counter assignment
            Assert.Equal(
                scenario.CounterId,
                dashboard.CounterId);

            Assert.Equal(
                "Test Counter",
                dashboard.CounterName);

            // Service assignment
            Assert.Equal(
                scenario.ServiceId,
                dashboard.ServiceId);

            Assert.Equal(
                "Test Service",
                dashboard.ServiceName);
        }
        finally
        {
            await CleanupScenarioAsync(scenario);
        }
    }

    [Fact]
    public async Task Dashboard_WithoutAssignedCounter_ReturnsNullCounterFields()
    {
        var scenario = await CreateScenarioAsync(
            assignCounter: false);

        try
        {
            using var client = _factory.CreateClient();

            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                "/api/employee/dashboard");

            request.Headers.Authorization =
                new AuthenticationHeaderValue(
                    "Bearer",
                    CreateEmployeeToken(
                        scenario.EmployeeId,
                        scenario.OrganizationId));

            var response = await client.SendAsync(request);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var json = await response.Content.ReadAsStringAsync();

            var dashboard =
                JsonSerializer.Deserialize<EmployeeDashboardResponse>(
                    json,
                    new JsonSerializerOptions(
                        JsonSerializerDefaults.Web));

            Assert.NotNull(dashboard);

            Assert.Equal(
                scenario.EmployeeId,
                dashboard.UserId);

            Assert.Equal(
                scenario.BranchId,
                dashboard.BranchId);

            Assert.Null(dashboard.CounterId);
            Assert.Null(dashboard.CounterName);
            Assert.Null(dashboard.CounterNumber);
            Assert.Null(dashboard.CounterIsActive);

            Assert.Null(dashboard.ServiceId);
            Assert.Null(dashboard.ServiceName);
            Assert.Null(dashboard.ServiceIsActive);
        }
        finally
        {
            await CleanupScenarioAsync(scenario);
        }
    }

    private string CreateEmployeeToken(
        int employeeId,
        int organizationId)
    {
        var configuration = _factory.Services
            .GetRequiredService<IConfiguration>();

        var key = Convert.FromBase64String(
            configuration["Jwt:Key"]!);

        var issuer = configuration["Jwt:Issuer"]!;
        var audience = configuration["Jwt:Audience"]!;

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

        var signingKey = new SymmetricSecurityKey(key);

        var credentials = new SigningCredentials(
            signingKey,
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(10),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler()
            .WriteToken(token);
    }

    private async Task<TestEmployeeScenario> CreateScenarioAsync(
        bool assignCounter)
    {
        var connectionFactory = _factory.Services
            .GetRequiredService<DbConnectionFactory>();

        await using var connection =
            connectionFactory.CreateConnection();

        await connection.OpenAsync();

        var uniqueId = Guid.NewGuid().ToString("N");

        var employeeEmail =
            $"employee-{uniqueId}@qless-test.local";

        var organizationId = await InsertAndGetIdAsync(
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

        var branchId = await InsertAndGetIdAsync(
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

        var serviceId = await InsertAndGetIdAsync(
            connection,
            """
            INSERT INTO dbo.Services
                (ServiceName, EstimatedDuration, OrganizationId)
            VALUES
                (@ServiceName, 10, @OrganizationId);

            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """,
            new SqlParameter("@ServiceName", "Test Service"),
            new SqlParameter("@OrganizationId", organizationId));

        // Create an administrator to satisfy EmployeeServices.AssignedByUserId.
        var adminId = await InsertAndGetIdAsync(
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

        var employeeId = await InsertAndGetIdAsync(
            connection,
            """
            INSERT INTO dbo.Users
                (FullName, Email, PasswordHash, Role, OrganizationId, BranchId)
            VALUES
                (@FullName, @Email, @PasswordHash, 'EMPLOYEE',
                 @OrganizationId, @BranchId);

            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """,
            new SqlParameter("@FullName", "Test Employee"),
            new SqlParameter("@Email", employeeEmail),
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
            employeeEmail,
            counterId);
    }

    private async Task CleanupScenarioAsync(
        TestEmployeeScenario scenario)
    {
        var connectionFactory = _factory.Services
            .GetRequiredService<DbConnectionFactory>();

        await using var connection =
            connectionFactory.CreateConnection();

        await connection.OpenAsync();

        await ExecuteAsync(
            connection,
            """
            DELETE FROM dbo.EmployeeServices
            WHERE EmployeeUserId = @EmployeeId;

            DELETE FROM dbo.Counters
            WHERE AssignedStaffId = @EmployeeId;

            DELETE FROM dbo.Users
            WHERE UserId IN (@EmployeeId, @AdminId);

            DELETE FROM dbo.Services
            WHERE ServiceId = @ServiceId;

            DELETE FROM dbo.Branches
            WHERE BranchId = @BranchId;

            DELETE FROM dbo.Organizations
            WHERE OrganizationId = @OrganizationId;
            """,
            new SqlParameter("@EmployeeId", scenario.EmployeeId),
            new SqlParameter("@AdminId", scenario.AdminId),
            new SqlParameter("@ServiceId", scenario.ServiceId),
            new SqlParameter("@BranchId", scenario.BranchId),
            new SqlParameter("@OrganizationId", scenario.OrganizationId));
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
        string EmployeeEmail,
        int? CounterId);
}