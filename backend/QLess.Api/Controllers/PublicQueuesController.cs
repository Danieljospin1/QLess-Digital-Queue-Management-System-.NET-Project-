
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using QLess.Api.Data;
using System;
using System.Collections.Generic;
using System.Data;
using System.Threading;
using System.Threading.Tasks;

namespace QLess.Api.Controllers;

[ApiController]
[Route("api")]
public class PublicQueuesController : ControllerBase
{
    private readonly DbConnectionFactory _dbFactory;
    private readonly ILogger<PublicQueuesController> _logger;

    public PublicQueuesController(
        DbConnectionFactory dbFactory,
        ILogger<PublicQueuesController> logger)
    {
        _dbFactory = dbFactory;
        _logger = logger;
    }

    // GET:
    // api/organizations/{id}/branches/{branchId}/services/{serviceId}/queues
    //
    // Returns today's queues for a service at a branch.
    [HttpGet("organizations/{id:int}/branches/{branchId:int}/services/{serviceId:int}/queues")]
    public async Task<IActionResult> GetServiceQueues(
        int id,
        int branchId,
        int serviceId,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var connection = _dbFactory.CreateConnection();
            await connection.OpenAsync(cancellationToken);

            // 1. Validate the organization, branch, service,
            // and whether the service is offered at this branch.
            const string validationSql = """
                SELECT o.TimeZoneId
                FROM dbo.Organizations o
                INNER JOIN dbo.Branches b
                    ON b.OrganizationId = o.OrganizationId
                INNER JOIN dbo.Services s
                    ON s.OrganizationId = o.OrganizationId
                WHERE o.OrganizationId = @OrganizationId
                  AND b.BranchId = @BranchId
                  AND s.ServiceId = @ServiceId
                  AND b.IsActive = 1
                  AND s.IsActive = 1
                  AND EXISTS
                  (
                      SELECT 1
                      FROM dbo.Counters c
                      WHERE c.BranchId = b.BranchId
                        AND c.ServiceId = s.ServiceId
                        AND c.IsActive = 1
                  );
                """;

            string? timeZoneId;

            await using (var command =
                new SqlCommand(validationSql, connection))
            {
                command.Parameters.Add(
                    "@OrganizationId", SqlDbType.Int).Value = id;

                command.Parameters.Add(
                    "@BranchId", SqlDbType.Int).Value = branchId;

                command.Parameters.Add(
                    "@ServiceId", SqlDbType.Int).Value = serviceId;

                var result = await command.ExecuteScalarAsync(
                    cancellationToken);

                timeZoneId = result as string;
            }

            if (timeZoneId == null)
            {
                return NotFound(new
                {
                    message = "The requested active branch or service was not found."
                });
            }

            // 2. Calculate today's date using the organization's timezone.
            if (!TryGetOrganizationLocalDate(
                timeZoneId,
                out DateTime localDate))
            {
                _logger.LogError(
                    "Invalid timezone {TimeZoneId} for organization {OrganizationId}.",
                    timeZoneId,
                    id);

                return StatusCode(500, new
                {
                    message = "The organization's timezone is not configured correctly."
                });
            }

            // 3. Retrieve all queues created today for this branch/service.
            const string queuesSql = """
                SELECT
                    q.QueueId,
                    q.QueueDate,
                    q.QueueStatus,

                    c.CounterId,
                    c.CounterName,
                    c.CounterNumber,

                    s.ServiceId,
                    s.ServiceName,

                    COUNT(t.TicketId) AS TotalTickets,

                    COALESCE(SUM(CASE
                        WHEN t.Status = 'WAITING' THEN 1
                        ELSE 0
                    END), 0) AS WaitingTickets,

                    COALESCE(SUM(CASE
                        WHEN t.Status = 'CALLED' THEN 1
                        ELSE 0
                    END), 0) AS CalledTickets,

                    COALESCE(SUM(CASE
                        WHEN t.Status = 'SERVED' THEN 1
                        ELSE 0
                    END), 0) AS CompletedTickets,

                    COALESCE(SUM(CASE
                        WHEN t.Status = 'SKIPPED' THEN 1
                        ELSE 0
                    END), 0) AS SkippedTickets,

                    COALESCE(SUM(CASE
                        WHEN t.Status = 'CANCELLED' THEN 1
                        ELSE 0
                    END), 0) AS CancelledTickets,

                    (
                        SELECT TOP (1) currentTicket.TicketNumber
                        FROM dbo.Tickets currentTicket
                        WHERE currentTicket.QueueId = q.QueueId
                          AND currentTicket.Status = 'CALLED'
                        ORDER BY currentTicket.CalledAt DESC,
                                 currentTicket.QueuePosition
                    ) AS CurrentTicketNumber

                FROM dbo.Queues q

                INNER JOIN dbo.Counters c
                    ON c.CounterId = q.CounterId
                   AND c.ServiceId = q.ServiceId

                INNER JOIN dbo.Branches b
                    ON b.BranchId = c.BranchId

                INNER JOIN dbo.Services s
                    ON s.ServiceId = q.ServiceId

                LEFT JOIN dbo.Tickets t
                    ON t.QueueId = q.QueueId

                WHERE b.OrganizationId = @OrganizationId
                  AND b.BranchId = @BranchId
                  AND s.ServiceId = @ServiceId
                  AND s.OrganizationId = @OrganizationId
                  AND b.IsActive = 1
                  AND c.IsActive = 1
                  AND s.IsActive = 1
                  AND q.QueueDate = @QueueDate

                GROUP BY
                    q.QueueId,
                    q.QueueDate,
                    q.QueueStatus,
                    q.CounterId,
                    c.CounterId,
                    c.CounterName,
                    c.CounterNumber,
                    s.ServiceId,
                    s.ServiceName

                ORDER BY c.CounterNumber;
                """;

            var queues = new List<object>();

            await using (var command =
                new SqlCommand(queuesSql, connection))
            {
                command.Parameters.Add(
                    "@OrganizationId", SqlDbType.Int).Value = id;

                command.Parameters.Add(
                    "@BranchId", SqlDbType.Int).Value = branchId;

                command.Parameters.Add(
                    "@ServiceId", SqlDbType.Int).Value = serviceId;

                command.Parameters.Add(
                    "@QueueDate", SqlDbType.Date).Value = localDate;

                await using var reader =
                    await command.ExecuteReaderAsync(cancellationToken);

                while (await reader.ReadAsync(cancellationToken))
                {
                    queues.Add(new
                    {
                        QueueId = reader.GetInt32(
                            reader.GetOrdinal("QueueId")),

                        QueueDate = reader.GetDateTime(
                            reader.GetOrdinal("QueueDate")),

                        QueueStatus = reader.GetString(
                            reader.GetOrdinal("QueueStatus")),

                        Counter = new
                        {
                            CounterId = reader.GetInt32(
                                reader.GetOrdinal("CounterId")),

                            CounterName = reader.GetString(
                                reader.GetOrdinal("CounterName")),

                            CounterNumber = reader.GetInt32(
                                reader.GetOrdinal("CounterNumber"))
                        },

                        Service = new
                        {
                            ServiceId = reader.GetInt32(
                                reader.GetOrdinal("ServiceId")),

                            ServiceName = reader.GetString(
                                reader.GetOrdinal("ServiceName"))
                        },

                        TotalTickets = reader.GetInt32(
                            reader.GetOrdinal("TotalTickets")),

                        WaitingTickets = reader.GetInt32(
                            reader.GetOrdinal("WaitingTickets")),

                        CalledTickets = reader.GetInt32(
                            reader.GetOrdinal("CalledTickets")),

                        CompletedTickets = reader.GetInt32(
                            reader.GetOrdinal("CompletedTickets")),

                        SkippedTickets = reader.GetInt32(
                            reader.GetOrdinal("SkippedTickets")),

                        CancelledTickets = reader.GetInt32(
                            reader.GetOrdinal("CancelledTickets")),

                        CurrentTicketNumber = reader.IsDBNull(
                            reader.GetOrdinal("CurrentTicketNumber"))
                            ? null
                            : reader.GetString(
                                reader.GetOrdinal("CurrentTicketNumber"))
                    });
                }
            }

            return Ok(new
            {
                OrganizationId = id,
                BranchId = branchId,
                ServiceId = serviceId,
                QueueDate = localDate,
                Queues = queues
            });
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error retrieving queues for organization {OrganizationId}, branch {BranchId}, service {ServiceId}.",
                id,
                branchId,
                serviceId);

            return StatusCode(500, new
            {
                message = "An error occurred while retrieving service queues."
            });
        }
    }


    // GET: api/queues/{queueId}
    //
    // Returns the public status of one queue.
    [HttpGet("queues/{queueId:int}")]
    public async Task<IActionResult> GetQueueDetails(
        int queueId,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var connection = _dbFactory.CreateConnection();
            await connection.OpenAsync(cancellationToken);

            // 1. Find the queue and its organization's timezone.
            // Only queues belonging to active branches,
            // counters, and services are publicly accessible.
            const string validationSql = """
                SELECT
                    o.TimeZoneId,
                    q.QueueDate
                FROM dbo.Queues q
                INNER JOIN dbo.Counters c
                    ON c.CounterId = q.CounterId
                   AND c.ServiceId = q.ServiceId
                INNER JOIN dbo.Branches b
                    ON b.BranchId = c.BranchId
                INNER JOIN dbo.Services s
                    ON s.ServiceId = q.ServiceId
                   AND s.OrganizationId = b.OrganizationId
                INNER JOIN dbo.Organizations o
                    ON o.OrganizationId = b.OrganizationId
                WHERE q.QueueId = @QueueId
                  AND b.IsActive = 1
                  AND c.IsActive = 1
                  AND s.IsActive = 1;
                """;

            string? timeZoneId = null;
            DateTime queueDate = DateTime.MinValue;

            await using (var command =
                new SqlCommand(validationSql, connection))
            {
                command.Parameters.Add(
                    "@QueueId", SqlDbType.Int).Value = queueId;

                await using var reader =
                    await command.ExecuteReaderAsync(cancellationToken);

                if (await reader.ReadAsync(cancellationToken))
                {
                    timeZoneId = reader.GetString(
                        reader.GetOrdinal("TimeZoneId"));

                    queueDate = reader.GetDateTime(
                        reader.GetOrdinal("QueueDate"));
                }
            }

            if (timeZoneId == null)
            {
                return NotFound(new
                {
                    message = "Queue not found."
                });
            }

            // 2. Only expose today's queue through this public endpoint.
            if (!TryGetOrganizationLocalDate(
                timeZoneId,
                out DateTime localDate))
            {
                _logger.LogError(
                    "Invalid timezone {TimeZoneId} for queue {QueueId}.",
                    timeZoneId,
                    queueId);

                return StatusCode(500, new
                {
                    message = "The organization's timezone is not configured correctly."
                });
            }

            if (queueDate.Date != localDate.Date)
            {
                return NotFound(new
                {
                    message = "Today's queue was not found."
                });
            }

            // 3. Retrieve queue details and ticket statistics.
            const string detailsSql = """
                SELECT
                    q.QueueId,
                    q.QueueDate,
                    q.QueueStatus,

                    c.CounterId,
                    c.CounterName,
                    c.CounterNumber,

                    s.ServiceId,
                    s.ServiceName,

                    COUNT(t.TicketId) AS TotalTickets,

                    COALESCE(SUM(CASE
                        WHEN t.Status = 'WAITING' THEN 1
                        ELSE 0
                    END), 0) AS WaitingTickets,

                    COALESCE(SUM(CASE
                        WHEN t.Status = 'CALLED' THEN 1
                        ELSE 0
                    END), 0) AS CalledTickets,

                    COALESCE(SUM(CASE
                        WHEN t.Status = 'SERVED' THEN 1
                        ELSE 0
                    END), 0) AS CompletedTickets,

                    COALESCE(SUM(CASE
                        WHEN t.Status = 'SKIPPED' THEN 1
                        ELSE 0
                    END), 0) AS SkippedTickets,

                    COALESCE(SUM(CASE
                        WHEN t.Status = 'CANCELLED' THEN 1
                        ELSE 0
                    END), 0) AS CancelledTickets,

                    (
                        SELECT TOP (1) currentTicket.TicketNumber
                        FROM dbo.Tickets currentTicket
                        WHERE currentTicket.QueueId = q.QueueId
                          AND currentTicket.Status = 'CALLED'
                        ORDER BY currentTicket.CalledAt DESC,
                                 currentTicket.QueuePosition
                    ) AS CurrentTicketNumber

                FROM dbo.Queues q

                INNER JOIN dbo.Counters c
                    ON c.CounterId = q.CounterId
                   AND c.ServiceId = q.ServiceId

                INNER JOIN dbo.Branches b
                    ON b.BranchId = c.BranchId

                INNER JOIN dbo.Services s
                    ON s.ServiceId = q.ServiceId
                   AND s.OrganizationId = b.OrganizationId

                LEFT JOIN dbo.Tickets t
                    ON t.QueueId = q.QueueId

                WHERE q.QueueId = @QueueId

                GROUP BY
                    q.QueueId,
                    q.QueueDate,
                    q.QueueStatus,
                    q.CounterId,
                    c.CounterId,
                    c.CounterName,
                    c.CounterNumber,
                    s.ServiceId,
                    s.ServiceName;
                """;

            await using var detailsCommand =
                new SqlCommand(detailsSql, connection);

            detailsCommand.Parameters.Add(
                "@QueueId", SqlDbType.Int).Value = queueId;

            await using var detailsReader =
                await detailsCommand.ExecuteReaderAsync(cancellationToken);

            if (!await detailsReader.ReadAsync(cancellationToken))
            {
                return NotFound(new
                {
                    message = "Queue not found."
                });
            }

            var queue = new
            {
                QueueId = detailsReader.GetInt32(
                    detailsReader.GetOrdinal("QueueId")),

                QueueDate = detailsReader.GetDateTime(
                    detailsReader.GetOrdinal("QueueDate")),

                QueueStatus = detailsReader.GetString(
                    detailsReader.GetOrdinal("QueueStatus")),

                Counter = new
                {
                    CounterId = detailsReader.GetInt32(
                        detailsReader.GetOrdinal("CounterId")),

                    CounterName = detailsReader.GetString(
                        detailsReader.GetOrdinal("CounterName")),

                    CounterNumber = detailsReader.GetInt32(
                        detailsReader.GetOrdinal("CounterNumber"))
                },

                Service = new
                {
                    ServiceId = detailsReader.GetInt32(
                        detailsReader.GetOrdinal("ServiceId")),

                    ServiceName = detailsReader.GetString(
                        detailsReader.GetOrdinal("ServiceName"))
                },

                TotalTickets = detailsReader.GetInt32(
                    detailsReader.GetOrdinal("TotalTickets")),

                WaitingTickets = detailsReader.GetInt32(
                    detailsReader.GetOrdinal("WaitingTickets")),

                CalledTickets = detailsReader.GetInt32(
                    detailsReader.GetOrdinal("CalledTickets")),

                CompletedTickets = detailsReader.GetInt32(
                    detailsReader.GetOrdinal("CompletedTickets")),

                SkippedTickets = detailsReader.GetInt32(
                    detailsReader.GetOrdinal("SkippedTickets")),

                CancelledTickets = detailsReader.GetInt32(
                    detailsReader.GetOrdinal("CancelledTickets")),

                CurrentTicketNumber = detailsReader.IsDBNull(
                    detailsReader.GetOrdinal("CurrentTicketNumber"))
                    ? null
                    : detailsReader.GetString(
                        detailsReader.GetOrdinal("CurrentTicketNumber"))
            };

            return Ok(queue);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error retrieving public queue {QueueId}.",
                queueId);

            return StatusCode(500, new
            {
                message = "An error occurred while retrieving queue information."
            });
        }
    }


    // Converts UTC time into the organization's local calendar date.
    private static bool TryGetOrganizationLocalDate(
        string timeZoneId,
        out DateTime localDate)
    {
        localDate = DateTime.MinValue;

        try
        {
            var timeZone =
                TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);

            localDate = TimeZoneInfo
                .ConvertTimeFromUtc(DateTime.UtcNow, timeZone)
                .Date;

            return true;
        }
        catch (TimeZoneNotFoundException)
        {
            return false;
        }
        catch (InvalidTimeZoneException)
        {
            return false;
        }
    }
}
