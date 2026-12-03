
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using QLess.Api.Data;
using QLess.Api.DTOs.Admin;
using System;
using System.Data;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;

namespace QLess.Api.Controllers;

[Authorize(Roles = "ADMIN")]
[ApiController]
[Route("api/admin/organization")]
public class AdminOrganizationController : ControllerBase
{
    private readonly DbConnectionFactory _dbConnectionFactory;
    private readonly ILogger<AdminOrganizationController> _logger;

    public AdminOrganizationController(
        DbConnectionFactory dbConnectionFactory,
        ILogger<AdminOrganizationController> logger)
    {
        _dbConnectionFactory = dbConnectionFactory;
        _logger = logger;
    }

    // GET: api/admin/organization
    [HttpGet]
    public async Task<IActionResult> GetOrganization(
        CancellationToken cancellationToken)
    {
        if (!TryGetOrganizationId(out int organizationId))
            return Forbid();

        const string sql = """
            SELECT
                OrganizationId,
                OrganizationName,
                Email,
                PhoneNumber,
                Address,
                TimeZoneId,
                CreatedAt
            FROM dbo.Organizations
            WHERE OrganizationId = @OrganizationId;
            """;

        await using var connection =
            _dbConnectionFactory.CreateConnection();

        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(sql, connection);

        command.Parameters.Add(
            "@OrganizationId", SqlDbType.Int).Value = organizationId;

        await using var reader =
            await command.ExecuteReaderAsync(cancellationToken);

        if (!await reader.ReadAsync(cancellationToken))
        {
            return NotFound(new
            {
                message = "Organization not found."
            });
        }

        var response = new OrganizationDetailsResponse
        {
            OrganizationId = reader.GetInt32(
                reader.GetOrdinal("OrganizationId")),

            OrganizationName = reader.GetString(
                reader.GetOrdinal("OrganizationName")),

            Email = reader.GetString(
                reader.GetOrdinal("Email")),

            PhoneNumber = reader.IsDBNull(
                reader.GetOrdinal("PhoneNumber"))
                ? null
                : reader.GetString(reader.GetOrdinal("PhoneNumber")),

            Address = reader.IsDBNull(
                reader.GetOrdinal("Address"))
                ? null
                : reader.GetString(reader.GetOrdinal("Address")),

            TimeZoneId = reader.GetString(
                reader.GetOrdinal("TimeZoneId")),

            CreatedAt = reader.GetDateTime(
                reader.GetOrdinal("CreatedAt"))
        };

        return Ok(response);
    }

    // PUT: api/admin/organization
    [HttpPut]
    public async Task<IActionResult> UpdateOrganization(
        [FromBody] UpdateOrganizationRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetOrganizationId(out int organizationId))
            return Forbid();

        // Validate timezone before updating the database.
        try
        {
            TimeZoneInfo.FindSystemTimeZoneById(request.TimeZoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            return BadRequest(new
            {
                message = "The supplied timezone is not recognized."
            });
        }
        catch (InvalidTimeZoneException)
        {
            return BadRequest(new
            {
                message = "The supplied timezone is invalid."
            });
        }

        const string sql = """
            UPDATE dbo.Organizations
            SET
                OrganizationName = @OrganizationName,
                Email = @Email,
                PhoneNumber = @PhoneNumber,
                Address = @Address,
                TimeZoneId = @TimeZoneId
            WHERE OrganizationId = @OrganizationId;

            SELECT @@ROWCOUNT;
            """;

        await using var connection =
            _dbConnectionFactory.CreateConnection();

        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(sql, connection);

        command.Parameters.Add(
            "@OrganizationId", SqlDbType.Int).Value = organizationId;

        command.Parameters.Add(
            "@OrganizationName", SqlDbType.NVarChar, 150).Value =
            request.OrganizationName.Trim();

        command.Parameters.Add(
            "@Email", SqlDbType.NVarChar, 150).Value =
            request.Email.Trim();

        command.Parameters.Add(
            "@PhoneNumber", SqlDbType.NVarChar, 20).Value =
            string.IsNullOrWhiteSpace(request.PhoneNumber)
                ? DBNull.Value
                : request.PhoneNumber.Trim();

        command.Parameters.Add(
            "@Address", SqlDbType.NVarChar, 250).Value =
            string.IsNullOrWhiteSpace(request.Address)
                ? DBNull.Value
                : request.Address.Trim();

        command.Parameters.Add(
            "@TimeZoneId", SqlDbType.NVarChar, 100).Value =
            request.TimeZoneId.Trim();

        try
        {
            var affectedRows = Convert.ToInt32(
                await command.ExecuteScalarAsync(cancellationToken));

            if (affectedRows == 0)
            {
                return NotFound(new
                {
                    message = "Organization not found."
                });
            }

            return Ok(new
            {
                message = "Organization details updated successfully."
            });
        }
        catch (SqlException ex) when (
            ex.Number == 2601 || ex.Number == 2627)
        {
            return Conflict(new
            {
                message = "An organization with this email already exists."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error updating organization {OrganizationId}",
                organizationId);

            return StatusCode(500, new
            {
                message = "An unexpected error occurred while updating the organization."
            });
        }
    }

    private bool TryGetOrganizationId(out int organizationId)
    {
        var claim = User.FindFirst("organizationId")?.Value;

        return int.TryParse(claim, out organizationId)
            && organizationId > 0;
    }
}
