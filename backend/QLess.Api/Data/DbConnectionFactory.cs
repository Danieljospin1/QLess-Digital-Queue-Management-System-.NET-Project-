namespace QLess.Api.Data;

using Microsoft.Data.SqlClient;



public class DbConnectionFactory
{
    private readonly string _connectionString;

    public DbConnectionFactory(IConfiguration configuration)
    {
        _connectionString =
    configuration.GetConnectionString("QLessConnection")
    ?? throw new InvalidOperationException(
        "Database connection string not found. " +
        "Please configure ConnectionStrings__QLessConnection in the root .env file."
    );
    }

    public SqlConnection CreateConnection()
    {
        return new SqlConnection(_connectionString);
    }
}
