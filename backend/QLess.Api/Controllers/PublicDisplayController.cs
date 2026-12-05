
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
[Route("api/public/branches")]
public class PublicDisplayController : ControllerBase
{
    private readonly DbConnectionFactory _dbFactory;
    private readonly ILogger<PublicDisplayController> _logger;

    public PublicDisplayController(
        DbConnectionFactory dbFactory,
        ILogger<PublicDisplayController> logger)
    {
        _dbFactory = dbFactory;
        _logger = logger;
    }

    // GET: api/public/branches/{branchId}/display-board
    [HttpGet("{branchId:int}/display-board")]
    public async Task<IActionResult> GetDisplayBoard(
        int branchId,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var connection = _dbFactory.CreateConnection();
            await connection.OpenAsync(cancellationToken);

            // 1. Validate the branch and retrieve its timezone.
            const string branchSql = """
                SELECT
                    b.BranchId,
                    b.BranchName,
                    o.TimeZoneId
                FROM dbo.Branches b
                INNER JOIN dbo.Organizations o
                    ON o.OrganizationId = b.OrganizationId
                WHERE b.BranchId = @BranchId
                  AND b.IsActive = 1;
                """;

            int returnedBranchId;
            string branchName;
            string timeZoneId;

            await using (var command =
                new SqlCommand(branchSql, connection))
            {
                command.Parameters.Add(
                    "@BranchId", SqlDbType.Int).Value = branchId;

                await using var reader =
                    await command.ExecuteReaderAsync(cancellationToken);

                if (!await reader.ReadAsync(cancellationToken))
                {
                    return NotFound(new
                    {
                        message = "Active branch not found."
                    });
                }

                returnedBranchId = reader.GetInt32(
                    reader.GetOrdinal("BranchId"));

                branchName = reader.GetString(
                    reader.GetOrdinal("BranchName"));

                timeZoneId = reader.GetString(
                    reader.GetOrdinal("TimeZoneId"));
            }

            // 2. Determine today's date in the organization's timezone.
            if (!TryGetOrganizationLocalDate(
                timeZoneId,
                out DateTime localDate))
            {
                _logger.LogError(
                    "Invalid timezone {TimeZoneId} for branch {BranchId}.",
                    timeZoneId,
                    branchId);

                return StatusCode(500, new
                {
                    message = "The organization's timezone is not configured correctly."
                });
            }

            // 3. Retrieve every active counter in this branch.
            // A counter remains in the result even if it has no queue today.
            // Only the first five active tickets per queue are returned.
            const string displaySql = """
                WITH ActiveTickets AS
                (
                    SELECT
                        t.TicketId,
                        t.QueueId,
                        t.TicketNumber,
                        t.QueuePosition,
                        t.Status,
                        ROW_NUMBER() OVER
                        (
                            PARTITION BY t.QueueId
                            ORDER BY t.QueuePosition ASC
                        ) AS RowNumber
                    FROM dbo.Tickets t
                    WHERE t.Status IN ('WAITING', 'CALLED')
                )
                SELECT
                    c.CounterId,
                    c.CounterName,
                    c.CounterNumber,

                    s.ServiceId,
                    s.ServiceName,

                    q.QueueId,
                    q.QueueDate,
                    q.QueueStatus,

                    t.TicketId,
                    t.TicketNumber,
                    t.QueuePosition,
                    t.Status AS TicketStatus

                FROM dbo.Counters c

                INNER JOIN dbo.Branches b
                    ON b.BranchId = c.BranchId

                INNER JOIN dbo.Services s
                    ON s.ServiceId = c.ServiceId
                   AND s.OrganizationId = b.OrganizationId

                LEFT JOIN dbo.Queues q
                    ON q.CounterId = c.CounterId
                   AND q.QueueDate = @QueueDate

                LEFT JOIN ActiveTickets t
                    ON t.QueueId = q.QueueId
                   AND t.RowNumber <= 5

                WHERE b.BranchId = @BranchId
                  AND b.IsActive = 1
                  AND c.IsActive = 1
                  AND s.IsActive = 1

                ORDER BY
                    c.CounterNumber,
                    t.QueuePosition;
                """;

            var counters = new List<DisplayCounterDto>();

            var countersById =
                new Dictionary<int, DisplayCounterDto>();

            await using (var command =
                new SqlCommand(displaySql, connection))
            {
                command.Parameters.Add(
                    "@BranchId", SqlDbType.Int).Value = branchId;

                command.Parameters.Add(
                    "@QueueDate", SqlDbType.Date).Value = localDate;

                await using var reader =
                    await command.ExecuteReaderAsync(cancellationToken);

                while (await reader.ReadAsync(cancellationToken))
                {
                    int counterId = reader.GetInt32(
                        reader.GetOrdinal("CounterId"));

                    // Create each counter only once.
                    if (!countersById.TryGetValue(
                        counterId, out var counter))
                    {
                        int? queueId = reader.IsDBNull(
                            reader.GetOrdinal("QueueId"))
                            ? null
                            : reader.GetInt32(
                                reader.GetOrdinal("QueueId"));

                        DateTime? queueDate = reader.IsDBNull(
                            reader.GetOrdinal("QueueDate"))
                            ? null
                            : reader.GetDateTime(
                                reader.GetOrdinal("QueueDate"));

                        string queueStatus = reader.IsDBNull(
                            reader.GetOrdinal("QueueStatus"))
                            ? "NOT_STARTED"
                            : reader.GetString(
                                reader.GetOrdinal("QueueStatus"));

                        counter = new DisplayCounterDto
                        {
                            CounterId = counterId,
                            CounterName = reader.GetString(
                                reader.GetOrdinal("CounterName")),
                            CounterNumber = reader.GetInt32(
                                reader.GetOrdinal("CounterNumber")),

                            ServiceId = reader.GetInt32(
                                reader.GetOrdinal("ServiceId")),
                            ServiceName = reader.GetString(
                                reader.GetOrdinal("ServiceName")),

                            QueueId = queueId,
                            QueueDate = queueDate,
                            QueueStatus = queueStatus
                        };

                        counters.Add(counter);
                        countersById.Add(counterId, counter);
                    }

                    // A queue may exist without any active tickets.
                    // In that case, the LEFT JOIN returns NULL ticket columns.
                    if (!reader.IsDBNull(
                        reader.GetOrdinal("TicketId")))
                    {
                        counter.Tickets.Add(new DisplayTicketDto
                        {
                            TicketId = reader.GetInt32(
                                reader.GetOrdinal("TicketId")),

                            TicketNumber = reader.GetString(
                                reader.GetOrdinal("TicketNumber")),

                            QueuePosition = reader.GetInt32(
                                reader.GetOrdinal("QueuePosition")),

                            Status = reader.GetString(
                                reader.GetOrdinal("TicketStatus"))
                        });
                    }
                }
            }

            return Ok(new
            {
                BranchId = returnedBranchId,
                BranchName = branchName,
                QueueDate = localDate,
                ServerTimeUtc = DateTime.UtcNow,
                Counters = counters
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
                "Error retrieving public display board for branch {BranchId}.",
                branchId);

            return StatusCode(500, new
            {
                message = "An error occurred while retrieving the display board."
            });
        }
    }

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

public class DisplayCounterDto
{
    public int CounterId { get; set; }
    public string CounterName { get; set; } = string.Empty;
    public int CounterNumber { get; set; }

    public int ServiceId { get; set; }
    public string ServiceName { get; set; } = string.Empty;

    public int? QueueId { get; set; }
    public DateTime? QueueDate { get; set; }
    public string QueueStatus { get; set; } = "NOT_STARTED";

    public List<DisplayTicketDto> Tickets { get; set; } = [];
}

public class DisplayTicketDto
{
    public int TicketId { get; set; }
    public string TicketNumber { get; set; } = string.Empty;
    public int QueuePosition { get; set; }
    public string Status { get; set; } = string.Empty;
}
