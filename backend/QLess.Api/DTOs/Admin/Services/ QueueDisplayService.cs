
using Microsoft.Data.SqlClient;
using QLess.Api.Data;
using System;
using System.Collections.Generic;
using System.Data;
using System.Threading;
using System.Threading.Tasks;

namespace QLess.Api.Services;

public class QueueDisplayService
{
    private readonly DbConnectionFactory _dbFactory;

    public QueueDisplayService(DbConnectionFactory dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<BranchDisplayBoardDto?> GetBranchDisplayBoardAsync(
        int branchId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = _dbFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        // 1. Retrieve branch information and its organization's timezone.
        const string branchSql = """
            SELECT
                b.BranchId,
                b.BranchName,
                o.OrganizationId,
                o.OrganizationName,
                o.TimeZoneId
            FROM dbo.Branches b
            INNER JOIN dbo.Organizations o
                ON o.OrganizationId = b.OrganizationId
            WHERE b.BranchId = @BranchId
              AND b.IsActive = 1;
            """;

        int organizationId;
        string organizationName;
        string branchName;
        string timeZoneId;

        await using (var command = new SqlCommand(branchSql, connection))
        {
            command.Parameters.Add(
                "@BranchId", SqlDbType.Int).Value = branchId;

            await using var reader =
                await command.ExecuteReaderAsync(cancellationToken);

            if (!await reader.ReadAsync(cancellationToken))
            {
                return null;
            }

            organizationId = reader.GetInt32(
                reader.GetOrdinal("OrganizationId"));

            organizationName = reader.GetString(
                reader.GetOrdinal("OrganizationName"));

            branchName = reader.GetString(
                reader.GetOrdinal("BranchName"));

            timeZoneId = reader.GetString(
                reader.GetOrdinal("TimeZoneId"));
        }

        // 2. Calculate the organization's current local date and time.
        TimeZoneInfo timeZone;

        try
        {
            timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }
        catch (TimeZoneNotFoundException ex)
        {
            throw new InvalidOperationException(
                $"Timezone '{timeZoneId}' for organization {organizationId} was not found.",
                ex);
        }
        catch (InvalidTimeZoneException ex)
        {
            throw new InvalidOperationException(
                $"Timezone '{timeZoneId}' for organization {organizationId} is invalid.",
                ex);
        }

        var serverTime = TimeZoneInfo.ConvertTime(
            DateTimeOffset.UtcNow,
            timeZone);

        var localDate = serverTime.Date;

        // 3. Retrieve all active counters and their current queue information.
        // OUTER APPLY ensures counters are returned even when they
        // have not started a queue today.
        const string boardSql = """
            SELECT
                c.CounterId,
                c.CounterName,
                c.CounterNumber,

                s.ServiceId,
                s.ServiceName,

                q.QueueId,
                q.QueueStatus,

                COALESCE(queueStats.WaitingTickets, 0)
                    AS WaitingTickets,

                COALESCE(queueStats.CalledTickets, 0)
                    AS CalledTickets,

                currentTicket.TicketNumber
                    AS CurrentTicketNumber,

                displayTicket.TicketNumber,
                displayTicket.QueuePosition,
                displayTicket.Status AS TicketStatus

            FROM dbo.Counters c

            INNER JOIN dbo.Branches b
                ON b.BranchId = c.BranchId

            INNER JOIN dbo.Services s
                ON s.ServiceId = c.ServiceId
               AND s.OrganizationId = b.OrganizationId

            LEFT JOIN dbo.Queues q
                ON q.CounterId = c.CounterId
               AND q.QueueDate = @QueueDate

            OUTER APPLY
            (
                SELECT
                    SUM(CASE
                        WHEN t.Status = 'WAITING' THEN 1
                        ELSE 0
                    END) AS WaitingTickets,

                    SUM(CASE
                        WHEN t.Status = 'CALLED' THEN 1
                        ELSE 0
                    END) AS CalledTickets

                FROM dbo.Tickets t
                WHERE t.QueueId = q.QueueId
            ) queueStats

            OUTER APPLY
            (
                SELECT TOP (1)
                    t.TicketNumber

                FROM dbo.Tickets t

                WHERE t.QueueId = q.QueueId
                  AND t.Status = 'CALLED'

                ORDER BY
                    t.CalledAt DESC,
                    t.QueuePosition
            ) currentTicket

            OUTER APPLY
            (
                SELECT TOP (5)
                    t.TicketNumber,
                    t.QueuePosition,
                    t.Status

                FROM dbo.Tickets t

                WHERE t.QueueId = q.QueueId
                  AND t.Status IN ('WAITING', 'CALLED')

                ORDER BY t.QueuePosition
            ) displayTicket

            WHERE c.BranchId = @BranchId
              AND c.IsActive = 1
              AND b.IsActive = 1

            ORDER BY
                c.CounterNumber,
                displayTicket.QueuePosition;
            """;

        var counters = new Dictionary<int, CounterDisplayDto>();

        await using (var command = new SqlCommand(boardSql, connection))
        {
            command.Parameters.Add(
                "@BranchId", SqlDbType.Int).Value = branchId;

            command.Parameters.Add(
                "@QueueDate", SqlDbType.Date).Value = localDate;

            await using var reader =
                await command.ExecuteReaderAsync(cancellationToken);

            while (await reader.ReadAsync(cancellationToken))
            {
                var counterId = reader.GetInt32(
                    reader.GetOrdinal("CounterId"));

                if (!counters.TryGetValue(counterId, out var counter))
                {
                    var queueIdOrdinal = reader.GetOrdinal("QueueId");
                    var queueStatusOrdinal = reader.GetOrdinal("QueueStatus");
                    var currentTicketOrdinal =
                        reader.GetOrdinal("CurrentTicketNumber");

                    counter = new CounterDisplayDto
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

                        QueueId = reader.IsDBNull(queueIdOrdinal)
                            ? null
                            : reader.GetInt32(queueIdOrdinal),

                        QueueStatus = reader.IsDBNull(queueStatusOrdinal)
                            ? "NOT_STARTED"
                            : reader.GetString(queueStatusOrdinal),

                        WaitingTickets = reader.GetInt32(
                            reader.GetOrdinal("WaitingTickets")),

                        CalledTickets = reader.GetInt32(
                            reader.GetOrdinal("CalledTickets")),

                        CurrentTicketNumber =
                            reader.IsDBNull(currentTicketOrdinal)
                                ? null
                                : reader.GetString(currentTicketOrdinal)
                    };

                    counters.Add(counterId, counter);
                }

                // A counter without a queue, or a queue without active
                // tickets, still appears in the response.
                var ticketNumberOrdinal =
                    reader.GetOrdinal("TicketNumber");

                if (!reader.IsDBNull(ticketNumberOrdinal))
                {
                    counter.Tickets.Add(new DisplayTicketDto
                    {
                        TicketNumber = reader.GetString(
                            ticketNumberOrdinal),

                        QueuePosition = reader.GetInt32(
                            reader.GetOrdinal("QueuePosition")),

                        Status = reader.GetString(
                            reader.GetOrdinal("TicketStatus"))
                    });
                }
            }
        }

        // 4. Return the complete public display-board snapshot.
        return new BranchDisplayBoardDto
        {
            OrganizationId = organizationId,
            OrganizationName = organizationName,
            BranchId = branchId,
            BranchName = branchName,
            ServerTime = serverTime,
            QueueDate = localDate,
            Counters = counters.Values.ToList()
        };
    }
}


// --------------------------------------------------
// Public display-board response models
// --------------------------------------------------

public class BranchDisplayBoardDto
{
    public int OrganizationId { get; set; }
    public string OrganizationName { get; set; } = string.Empty;

    public int BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;

    public DateTimeOffset ServerTime { get; set; }
    public DateTime QueueDate { get; set; }

    public List<CounterDisplayDto> Counters { get; set; } = [];
}


public class CounterDisplayDto
{
    public int CounterId { get; set; }
    public string CounterName { get; set; } = string.Empty;
    public int CounterNumber { get; set; }

    public int ServiceId { get; set; }
    public string ServiceName { get; set; } = string.Empty;

    public int? QueueId { get; set; }
    public string QueueStatus { get; set; } = "NOT_STARTED";

    public int WaitingTickets { get; set; }
    public int CalledTickets { get; set; }

    public string? CurrentTicketNumber { get; set; }

    public List<DisplayTicketDto> Tickets { get; set; } = [];
}


public class DisplayTicketDto
{
    public string TicketNumber { get; set; } = string.Empty;
    public int QueuePosition { get; set; }
    public string Status { get; set; } = string.Empty;
}
