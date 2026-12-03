
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using QLess.Api.Data;
using QLess.Api.DTOs.Admin;
using System;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;

namespace QLess.Api.Controllers;

[Authorize(Roles = "ADMIN")]
[ApiController]
[Route("api/admin/dashboard")]
public class AdminDashboardController : ControllerBase
{
    private readonly DbConnectionFactory _dbConnectionFactory;

    public AdminDashboardController(
        DbConnectionFactory dbConnectionFactory)
    {
        _dbConnectionFactory = dbConnectionFactory;
    }

    [HttpGet("overview")]
    public async Task<IActionResult> GetOverview(
        CancellationToken cancellationToken)
    {
        // Obtain organization ID from the authenticated JWT.
        var organizationIdClaim =
            User.FindFirst("organizationId")?.Value;

        if (!int.TryParse(organizationIdClaim, out int organizationId))
        {
            return Forbid();
        }

        await using var connection =
            _dbConnectionFactory.CreateConnection();

        await connection.OpenAsync(cancellationToken);

        var response = new AdminDashboardOverviewResponse();

        // 1. Organization information and dashboard summary.
        const string summarySql = """
            SELECT
                o.OrganizationId,
                o.OrganizationName,

                (SELECT COUNT(*)
                 FROM dbo.Services s
                 WHERE s.OrganizationId = o.OrganizationId)
                    AS TotalServices,

                (SELECT COUNT(*)
                 FROM dbo.Services s
                 WHERE s.OrganizationId = o.OrganizationId
                   AND s.IsActive = 1)
                    AS ActiveServices,

                (SELECT COUNT(*)
                 FROM dbo.Users u
                 WHERE u.OrganizationId = o.OrganizationId
                   AND u.Role = 'EMPLOYEE')
                    AS TotalEmployees,

                (SELECT COUNT(*)
                 FROM dbo.Tickets t
                 INNER JOIN dbo.Services s
                    ON s.ServiceId = t.ServiceId
                 WHERE s.OrganizationId = o.OrganizationId
                   AND t.CreatedAt >= @StartUtc
                   AND t.CreatedAt < @EndUtc)
                    AS TotalTicketsToday,

                (SELECT COUNT(*)
                 FROM dbo.Tickets t
                 INNER JOIN dbo.Services s
                    ON s.ServiceId = t.ServiceId
                 WHERE s.OrganizationId = o.OrganizationId
                   AND t.Status = 'WAITING')
                    AS WaitingCustomers,

                (SELECT COUNT(*)
                 FROM dbo.Tickets t
                 INNER JOIN dbo.Services s
                    ON s.ServiceId = t.ServiceId
                 WHERE s.OrganizationId = o.OrganizationId
                   AND t.Status = 'SERVING')
                    AS CurrentlyServing,

                (SELECT COUNT(*)
                 FROM dbo.Tickets t
                 INNER JOIN dbo.Services s
                    ON s.ServiceId = t.ServiceId
                 WHERE s.OrganizationId = o.OrganizationId
                   AND t.Status = 'SERVED'
                   AND t.CompletedAt >= @StartUtc
                   AND t.CompletedAt < @EndUtc)
                    AS CompletedToday,

                (SELECT COUNT(*)
                 FROM dbo.Tickets t
                 INNER JOIN dbo.Services s
                    ON s.ServiceId = t.ServiceId
                 WHERE s.OrganizationId = o.OrganizationId
                   AND t.Status = 'CANCELLED'
                   AND t.CreatedAt >= @StartUtc
                   AND t.CreatedAt < @EndUtc)
                    AS CancelledToday,

                (SELECT COUNT(*)
                 FROM dbo.Tickets t
                 INNER JOIN dbo.Services s
                    ON s.ServiceId = t.ServiceId
                 WHERE s.OrganizationId = o.OrganizationId
                   AND t.JoinMethod = 'REMOTE'
                   AND t.CreatedAt >= @StartUtc
                   AND t.CreatedAt < @EndUtc)
                    AS RemoteTicketsToday,

                (SELECT COUNT(*)
                 FROM dbo.Tickets t
                 INNER JOIN dbo.Services s
                    ON s.ServiceId = t.ServiceId
                 WHERE s.OrganizationId = o.OrganizationId
                   AND t.JoinMethod = 'ONSITE'
                   AND t.CreatedAt >= @StartUtc
                   AND t.CreatedAt < @EndUtc)
                    AS OnsiteTicketsToday

            FROM dbo.Organizations o
            WHERE o.OrganizationId = @OrganizationId;
            """;

        // Get the organization's timezone.
        const string timezoneSql = """
            SELECT TimeZoneId
            FROM dbo.Organizations
            WHERE OrganizationId = @OrganizationId;
            """;

        await using var timezoneCommand =
            new SqlCommand(timezoneSql, connection);

        timezoneCommand.Parameters.AddWithValue(
            "@OrganizationId", organizationId);

        var timezoneResult =
            await timezoneCommand.ExecuteScalarAsync(cancellationToken);

        if (timezoneResult is null || timezoneResult == DBNull.Value)
        {
            return NotFound(new
            {
                message = "Organization not found."
            });
        }

        var timeZoneId = Convert.ToString(timezoneResult)!;

        TimeZoneInfo timeZone;

        try
        {
            timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            return StatusCode(500, new
            {
                message = "The organization's configured timezone is invalid."
            });
        }
        catch (InvalidTimeZoneException)
        {
            return StatusCode(500, new
            {
                message = "The organization's configured timezone is invalid."
            });
        }

        // Determine the organization's local calendar day.
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.UtcNow, timeZone);

        var localStart = DateTime.SpecifyKind(
            localNow.Date, DateTimeKind.Unspecified);

        var localEnd = localStart.AddDays(1);

        // Convert local day boundaries into UTC.
        var startUtc = TimeZoneInfo.ConvertTimeToUtc(
            localStart, timeZone);

        var endUtc = TimeZoneInfo.ConvertTimeToUtc(
            localEnd, timeZone);

        await using var summaryCommand =
            new SqlCommand(summarySql, connection);

        summaryCommand.Parameters.AddWithValue(
            "@OrganizationId", organizationId);

        summaryCommand.Parameters.Add(
            "@StartUtc", System.Data.SqlDbType.DateTime2).Value =
            startUtc;

        summaryCommand.Parameters.Add(
            "@EndUtc", System.Data.SqlDbType.DateTime2).Value =
            endUtc;

        await using (var reader =
            await summaryCommand.ExecuteReaderAsync(cancellationToken))
        {
            if (!await reader.ReadAsync(cancellationToken))
            {
                return NotFound(new
                {
                    message = "Organization not found."
                });
            }

            response.Organization = new OrganizationOverview
            {
                OrganizationId = reader.GetInt32(
                    reader.GetOrdinal("OrganizationId")),

                OrganizationName = reader.GetString(
                    reader.GetOrdinal("OrganizationName"))
            };

            response.Summary = new DashboardSummary
            {
                TotalServices = reader.GetInt32(
                    reader.GetOrdinal("TotalServices")),

                ActiveServices = reader.GetInt32(
                    reader.GetOrdinal("ActiveServices")),

                TotalEmployees = reader.GetInt32(
                    reader.GetOrdinal("TotalEmployees")),

                TotalTicketsToday = reader.GetInt32(
                    reader.GetOrdinal("TotalTicketsToday")),

                WaitingCustomers = reader.GetInt32(
                    reader.GetOrdinal("WaitingCustomers")),

                CurrentlyServing = reader.GetInt32(
                    reader.GetOrdinal("CurrentlyServing")),

                CompletedToday = reader.GetInt32(
                    reader.GetOrdinal("CompletedToday")),

                CancelledToday = reader.GetInt32(
                    reader.GetOrdinal("CancelledToday")),

                RemoteTicketsToday = reader.GetInt32(
                    reader.GetOrdinal("RemoteTicketsToday")),

                OnsiteTicketsToday = reader.GetInt32(
                    reader.GetOrdinal("OnsiteTicketsToday"))
            };
        }

        // 2. Retrieve queue statistics for each service.
        const string servicesSql = """
            SELECT
                s.ServiceId,
                s.ServiceName,
                s.IsActive,

                ISNULL(q.QueueStatus, 'NOT_STARTED') AS QueueStatus,

                COUNT(CASE
                    WHEN t.Status = 'WAITING' THEN 1
                END) AS WaitingCount,

                COUNT(CASE
                    WHEN t.Status = 'SERVING' THEN 1
                END) AS ServingCount,

                COUNT(CASE
                    WHEN t.Status = 'SERVED'
                     AND t.CompletedAt >= @StartUtc
                     AND t.CompletedAt < @EndUtc
                    THEN 1
                END) AS CompletedCount

            FROM dbo.Services s

            LEFT JOIN dbo.Queues q
                ON q.ServiceId = s.ServiceId
                AND q.QueueDate = @LocalDate

            LEFT JOIN dbo.Tickets t
                ON t.QueueId = q.QueueId
                AND t.ServiceId = s.ServiceId

            WHERE s.OrganizationId = @OrganizationId

            GROUP BY
                s.ServiceId,
                s.ServiceName,
                s.IsActive,
                q.QueueStatus

            ORDER BY s.ServiceName;
            """;

        await using var servicesCommand =
            new SqlCommand(servicesSql, connection);

        servicesCommand.Parameters.AddWithValue(
            "@OrganizationId", organizationId);

        servicesCommand.Parameters.Add(
            "@LocalDate", System.Data.SqlDbType.Date).Value =
            localStart.Date;

        servicesCommand.Parameters.Add(
            "@StartUtc", System.Data.SqlDbType.DateTime2).Value =
            startUtc;

        servicesCommand.Parameters.Add(
            "@EndUtc", System.Data.SqlDbType.DateTime2).Value =
            endUtc;

        await using (var reader =
            await servicesCommand.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                response.Services.Add(new ServiceQueueOverview
                {
                    ServiceId = reader.GetInt32(
                        reader.GetOrdinal("ServiceId")),

                    ServiceName = reader.GetString(
                        reader.GetOrdinal("ServiceName")),

                    IsActive = reader.GetBoolean(
                        reader.GetOrdinal("IsActive")),

                    QueueStatus = reader.GetString(
                        reader.GetOrdinal("QueueStatus")),

                    WaitingCount = reader.GetInt32(
                        reader.GetOrdinal("WaitingCount")),

                    ServingCount = reader.GetInt32(
                        reader.GetOrdinal("ServingCount")),

                    CompletedCount = reader.GetInt32(
                        reader.GetOrdinal("CompletedCount"))
                });
            }
        }

        return Ok(response);
    }
}
