
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using QLess.Api.Data;
using QLess.Api.Tests.Infrastructure;
using System.Threading.Tasks;

namespace QLess.Api.Tests.Database;

public class DatabaseConnectionTests
    : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public DatabaseConnectionTests(
        CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task DatabaseConnection_ShouldConnectToTestDatabase()
    {
        // Arrange
        var connectionFactory = _factory.Services
            .GetRequiredService<DbConnectionFactory>();

        await using var connection =
            connectionFactory.CreateConnection();

        // Act
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            "SELECT DB_NAME();",
            connection);

        var databaseName =
            await command.ExecuteScalarAsync();

        // Assert
        Assert.Equal("QLess_TestDB", databaseName);
    }
}
