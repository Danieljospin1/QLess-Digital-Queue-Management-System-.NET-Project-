namespace QLess.Api.Data;

using Microsoft.Data.SqlClient;



public class DbConnectionFactory
{
    private readonly string _connectionString;

    public DbConnectionFactory(IConfiguration configuration)
    {
        var connectionString =
            configuration.GetConnectionString("QLessConnection");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "QLessConnection was not found in application configuration.");
        }

        var builder =
            new SqlConnectionStringBuilder(connectionString);

        Console.WriteLine(
            $"[DB DIAGNOSTIC] Server: {builder.DataSource}");

        Console.WriteLine(
            $"[DB DIAGNOSTIC] Database: {builder.InitialCatalog}");

        Console.WriteLine(
            $"[DB DIAGNOSTIC] User ID configured: {!string.IsNullOrWhiteSpace(builder.UserID)}");

        Console.WriteLine(
            $"[DB DIAGNOSTIC] Password configured: {!string.IsNullOrWhiteSpace(builder.Password)}");

        _connectionString = connectionString;
    }

    public SqlConnection CreateConnection()
    {
        return new SqlConnection(_connectionString);
    }
}
