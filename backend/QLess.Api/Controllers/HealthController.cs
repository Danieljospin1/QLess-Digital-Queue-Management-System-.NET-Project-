
using Microsoft.AspNetCore.Mvc;
using QLess.Api.Data;

namespace QLess.Api.Controllers;

[ApiController]
[Route("api/health")]
public class HealthController : ControllerBase
{
    private readonly DbConnectionFactory _dbFactory;
    private readonly ILogger<HealthController> _logger;

    public HealthController(
        DbConnectionFactory dbFactory,
        ILogger<HealthController> logger)
    {
        _dbFactory = dbFactory;
        _logger = logger;
    }

    [HttpGet("database")]
    public async Task<IActionResult> CheckDatabase()
    {
        try
        {
            await using var connection =
                _dbFactory.CreateConnection();

            await connection.OpenAsync();

            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT DB_NAME()";

            var databaseName =
                await command.ExecuteScalarAsync();

            return Ok(new
            {
                status = "Connected",
                database = databaseName
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Database connection failed.");

            return StatusCode(503, new
            {
                status = "Unavailable",
                message = "Could not connect to the database. Check your SQL Server configuration."
            });
        }
    }
}
