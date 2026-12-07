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
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.Tasks;

namespace QLess.Api.Tests.Employee;

public class EmployeeProfileTests
    : IClassFixture<CustomWebApplicationFactory>
{
    private const string InitialPassword = "Initial-Password-123";

    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    private readonly CustomWebApplicationFactory _factory;

    public EmployeeProfileTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task GetProfile_ReturnsIdentityAssignmentAndServices()
    {
        var scenario = await CreateScenarioAsync();

        try
        {
            using var client = CreateEmployeeClient(scenario);

            var response = await client.GetAsync("/api/employee/profile");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var profile = await response.Content
                .ReadFromJsonAsync<EmployeeProfileResponse>(JsonOptions);

            Assert.NotNull(profile);
            Assert.Equal(scenario.EmployeeId, profile.UserId);
            Assert.Equal(scenario.EmployeeEmail, profile.Email);
            Assert.Equal("EMPLOYEE", profile.Role);
            Assert.Equal(scenario.OrganizationId, profile.OrganizationId);
            Assert.Equal(scenario.BranchId, profile.BranchId);
            Assert.Equal(scenario.CounterId, profile.CounterId);
            Assert.Equal("Test Counter", profile.CounterName);
            Assert.Equal("Test Service", profile.CounterServiceName);

            var service = Assert.Single(profile.AssignedServices);
            Assert.Equal(scenario.ServiceId, service.ServiceId);
        }
        finally
        {
            await CleanupScenarioAsync(scenario);
        }
    }

    [Fact]
    public async Task GetProfile_WithTokenForAnotherOrganization_IsForbidden()
    {
        var scenario = await CreateScenarioAsync();

        try
        {
            using var client = CreateEmployeeClient(
                scenario,
                organizationIdOverride: scenario.OrganizationId + 100000);

            var response = await client.GetAsync("/api/employee/profile");

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }
        finally
        {
            await CleanupScenarioAsync(scenario);
        }
    }

    [Fact]
    public async Task UpdateProfile_ChangesNameAndPhoneOnly()
    {
        var scenario = await CreateScenarioAsync();

        try
        {
            using var client = CreateEmployeeClient(scenario);

            var updateResponse = await client.PutAsJsonAsync(
                "/api/employee/profile",
                new
                {
                    fullName = "  Updated Employee  ",
                    phoneNumber = "+250700000099"
                });

            Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);

            var profile = await (await client.GetAsync("/api/employee/profile"))
                .Content.ReadFromJsonAsync<EmployeeProfileResponse>(JsonOptions);

            Assert.NotNull(profile);
            Assert.Equal("Updated Employee", profile.FullName);
            Assert.Equal("+250700000099", profile.PhoneNumber);
            Assert.Equal(scenario.EmployeeEmail, profile.Email);
        }
        finally
        {
            await CleanupScenarioAsync(scenario);
        }
    }

    [Fact]
    public async Task ChangePassword_WithWrongCurrentPassword_ReturnsBadRequest()
    {
        var scenario = await CreateScenarioAsync();

        try
        {
            using var client = CreateEmployeeClient(scenario);

            var response = await client.PatchAsJsonAsync(
                "/api/employee/profile/password",
                new
                {
                    currentPassword = "Not-The-Password-1",
                    newPassword = "Brand-New-Password-456"
                });

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

            var storedHash = await GetPasswordHashAsync(scenario.EmployeeId);
            Assert.True(BCrypt.Net.BCrypt.Verify(InitialPassword, storedHash));
        }
        finally
        {
            await CleanupScenarioAsync(scenario);
        }
    }

    [Fact]
    public async Task ChangePassword_WithCorrectCurrentPassword_StoresNewHash()
    {
        var scenario = await CreateScenarioAsync();

        try
        {
            using var client = CreateEmployeeClient(scenario);

            const string newPassword = "Brand-New-Password-456";

            var response = await client.PatchAsJsonAsync(
                "/api/employee/profile/password",
                new
                {
                    currentPassword = InitialPassword,
                    newPassword
                });

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var storedHash = await GetPasswordHashAsync(scenario.EmployeeId);
            Assert.True(BCrypt.Net.BCrypt.Verify(newPassword, storedHash));
            Assert.False(BCrypt.Net.BCrypt.Verify(InitialPassword, storedHash));
        }
        finally
        {
            await CleanupScenarioAsync(scenario);
        }
    }

    [Fact]
    public async Task GetProfile_WithoutToken_IsUnauthorized()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/employee/profile");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private HttpClient CreateEmployeeClient(
        TestEmployeeScenario scenario,
        int? organizationIdOverride = null)
    {
        var client = _factory.CreateClient();

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer",
                CreateEmployeeToken(
                    scenario.EmployeeId,
                    organizationIdOverride ?? scenario.OrganizationId));

        return client;
    }

    private string CreateEmployeeToken(int employeeId, int organizationId)
    {
        var configuration = _factory.Services
            .GetRequiredService<IConfiguration>();

        var key = Convert.FromBase64String(configuration["Jwt:Key"]!);

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, employeeId.ToString()),
            new Claim("role", "EMPLOYEE"),
            new Claim("organizationId", organizationId.ToString())
        };

        var token = new JwtSecurityToken(
            issuer: configuration["Jwt:Issuer"],
            audience: configuration["Jwt:Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(10),
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(key),
                SecurityAlgorithms.HmacSha256));

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private async Task<string> GetPasswordHashAsync(int employeeId)
    {
        await using var connection = await OpenConnectionAsync();

        await using var command = new SqlCommand(
            "SELECT PasswordHash FROM dbo.Users WHERE UserId = @EmployeeId;",
            connection);

        command.Parameters.AddWithValue("@EmployeeId", employeeId);

        return (string)(await command.ExecuteScalarAsync())!;
    }

    private async Task<SqlConnection> OpenConnectionAsync()
    {
        var connection = _factory.Services
            .GetRequiredService<DbConnectionFactory>()
            .CreateConnection();

        await connection.OpenAsync();

        return connection;
    }

    private async Task<TestEmployeeScenario> CreateScenarioAsync()
    {
        await using var connection = await OpenConnectionAsync();

        var uniqueId = Guid.NewGuid().ToString("N");
        var employeeEmail = $"employee-{uniqueId}@qless-test.local";

        var organizationId = await InsertAndGetIdAsync(
            connection,
            """
            INSERT INTO dbo.Organizations (OrganizationName, Email)
            VALUES (@Name, @Email);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """,
            new SqlParameter("@Name", $"Test Organization {uniqueId}"),
            new SqlParameter("@Email", $"org-{uniqueId}@qless-test.local"));

        var branchId = await InsertAndGetIdAsync(
            connection,
            """
            INSERT INTO dbo.Branches (OrganizationId, BranchName)
            VALUES (@OrganizationId, @BranchName);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """,
            new SqlParameter("@OrganizationId", organizationId),
            new SqlParameter("@BranchName", $"Test Branch {uniqueId}"));

        var serviceId = await InsertAndGetIdAsync(
            connection,
            """
            INSERT INTO dbo.Services (ServiceName, EstimatedDuration, OrganizationId)
            VALUES ('Test Service', 10, @OrganizationId);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """,
            new SqlParameter("@OrganizationId", organizationId));

        var adminId = await InsertAndGetIdAsync(
            connection,
            """
            INSERT INTO dbo.Users (FullName, Email, PasswordHash, Role, OrganizationId)
            VALUES ('Test Administrator', @Email, 'test-only-password-hash', 'ADMIN', @OrganizationId);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """,
            new SqlParameter("@Email", $"admin-{uniqueId}@qless-test.local"),
            new SqlParameter("@OrganizationId", organizationId));

        var employeeId = await InsertAndGetIdAsync(
            connection,
            """
            INSERT INTO dbo.Users
                (FullName, Email, PasswordHash, Role, OrganizationId, BranchId)
            VALUES
                ('Test Employee', @Email, @PasswordHash, 'EMPLOYEE', @OrganizationId, @BranchId);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """,
            new SqlParameter("@Email", employeeEmail),
            new SqlParameter("@PasswordHash", BCrypt.Net.BCrypt.HashPassword(InitialPassword)),
            new SqlParameter("@OrganizationId", organizationId),
            new SqlParameter("@BranchId", branchId));

        await InsertAndGetIdAsync(
            connection,
            """
            INSERT INTO dbo.EmployeeServices
                (EmployeeUserId, ServiceId, OrganizationId, BranchId, AssignedByUserId)
            VALUES
                (@EmployeeId, @ServiceId, @OrganizationId, @BranchId, @AdminId);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """,
            new SqlParameter("@EmployeeId", employeeId),
            new SqlParameter("@ServiceId", serviceId),
            new SqlParameter("@OrganizationId", organizationId),
            new SqlParameter("@BranchId", branchId),
            new SqlParameter("@AdminId", adminId));

        var counterId = await InsertAndGetIdAsync(
            connection,
            """
            INSERT INTO dbo.Counters
                (CounterName, CounterNumber, ServiceId, BranchId, AssignedStaffId)
            VALUES
                ('Test Counter', 1, @ServiceId, @BranchId, @EmployeeId);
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
            employeeEmail,
            counterId);
    }

    private async Task CleanupScenarioAsync(TestEmployeeScenario scenario)
    {
        await using var connection = await OpenConnectionAsync();

        await using var command = new SqlCommand(
            """
            DELETE FROM dbo.EmployeeServices WHERE EmployeeUserId = @EmployeeId;
            DELETE FROM dbo.Counters WHERE AssignedStaffId = @EmployeeId;
            DELETE FROM dbo.Users WHERE UserId IN (@EmployeeId, @AdminId);
            DELETE FROM dbo.Services WHERE ServiceId = @ServiceId;
            DELETE FROM dbo.Branches WHERE BranchId = @BranchId;
            DELETE FROM dbo.Organizations WHERE OrganizationId = @OrganizationId;
            """,
            connection);

        command.Parameters.AddWithValue("@EmployeeId", scenario.EmployeeId);
        command.Parameters.AddWithValue("@AdminId", scenario.AdminId);
        command.Parameters.AddWithValue("@ServiceId", scenario.ServiceId);
        command.Parameters.AddWithValue("@BranchId", scenario.BranchId);
        command.Parameters.AddWithValue("@OrganizationId", scenario.OrganizationId);

        await command.ExecuteNonQueryAsync();
    }

    private static async Task<int> InsertAndGetIdAsync(
        SqlConnection connection,
        string sql,
        params SqlParameter[] parameters)
    {
        await using var command = new SqlCommand(sql, connection);

        command.Parameters.AddRange(parameters);

        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    private sealed record TestEmployeeScenario(
        int OrganizationId,
        int BranchId,
        int ServiceId,
        int AdminId,
        int EmployeeId,
        string EmployeeEmail,
        int CounterId);
}
