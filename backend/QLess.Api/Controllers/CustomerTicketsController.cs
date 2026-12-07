
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using QLess.Api.Data;
using QLess.Api.DTOs.Customer.Tickets;
using System;
using System.Collections.Generic;
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using QLess.Api.Services;
using System.Security.Claims;

namespace QLess.Api.Controllers;

[ApiController]
[Route("api/customer/tickets")]
[Authorize(Roles = "CUSTOMER")]
public class CustomerTicketsController : ControllerBase
{
    private readonly DbConnectionFactory _connectionFactory;
    private readonly ILogger<CustomerTicketsController> _logger;
    private readonly QueueDisplayBroadcaster _displayBroadcaster;
    private readonly CustomerNotificationBroadcaster _customerNotificationBroadcaster;

    public CustomerTicketsController(
    DbConnectionFactory connectionFactory,
    QueueDisplayBroadcaster displayBroadcaster,
    CustomerNotificationBroadcaster customerNotificationBroadcaster,
    ILogger<CustomerTicketsController> logger)
    {
        _connectionFactory = connectionFactory;
        _displayBroadcaster = displayBroadcaster;
        _customerNotificationBroadcaster = customerNotificationBroadcaster;
        _logger = logger;
    }


    private bool TryGetCustomerId(out int customerId)
    {
        var userId =
            User.FindFirstValue("nameid")
            ?? User.FindFirstValue(ClaimTypes.NameIdentifier);

        return int.TryParse(userId, out customerId)
            && customerId > 0;
    }


    // POST: api/customer/tickets/join
    [HttpPost("join")]
    public async Task<IActionResult> JoinQueue(
        [FromBody] JoinQueueRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetCustomerId(out int customerId))
        {
            return Unauthorized(new
            {
                message = "Customer identity is missing from your access token."
            });
        }

        string joinMethod = request.JoinMethod.Trim().ToUpperInvariant();

        try
        {
            await using var connection =
                _connectionFactory.CreateConnection();

            await connection.OpenAsync(cancellationToken);

            await using var transaction =
                (SqlTransaction)await connection.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);

            try
            {
                // 1. Lock and validate the customer.
                const string customerSql = """
                    SELECT UserId
                    FROM dbo.Users WITH (UPDLOCK, HOLDLOCK)
                    WHERE UserId = @CustomerId
                      AND Role = 'CUSTOMER'
                      AND IsActive = 1;
                    """;

                await using (var command = new SqlCommand(
                    customerSql, connection, transaction))
                {
                    command.Parameters.Add(
                        "@CustomerId", SqlDbType.Int).Value = customerId;

                    var result = await command.ExecuteScalarAsync(
                        cancellationToken);

                    if (result == null)
                    {
                        await transaction.RollbackAsync(
                            CancellationToken.None);

                        return Unauthorized(new
                        {
                            message = "Your customer account is inactive or unavailable."
                        });
                    }
                }

                // 2. Validate the selected branch and service.
                // A service is offered at a branch when that branch
                // has at least one active counter for the service.
                const string branchServiceSql = """
                    SELECT o.TimeZoneId
                    FROM dbo.Branches b WITH (UPDLOCK, HOLDLOCK)
                    INNER JOIN dbo.Organizations o
                        ON o.OrganizationId = b.OrganizationId
                    INNER JOIN dbo.Services s
                        ON s.OrganizationId = b.OrganizationId
                    WHERE b.BranchId = @BranchId
                      AND b.IsActive = 1
                      AND s.ServiceId = @ServiceId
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

                await using (var command = new SqlCommand(
                    branchServiceSql, connection, transaction))
                {
                    command.Parameters.Add(
                        "@BranchId", SqlDbType.Int).Value = request.BranchId;

                    command.Parameters.Add(
                        "@ServiceId", SqlDbType.Int).Value = request.ServiceId;

                    var result = await command.ExecuteScalarAsync(
                        cancellationToken);

                    timeZoneId = result as string;
                }

                if (string.IsNullOrWhiteSpace(timeZoneId))
                {
                    await transaction.RollbackAsync(
                        CancellationToken.None);

                    return NotFound(new
                    {
                        message = "The selected service is not available at this branch."
                    });
                }

                // 3. Calculate the current date using the
                // organization's timezone.
                TimeZoneInfo timeZone;

                try
                {
                    timeZone = TimeZoneInfo.FindSystemTimeZoneById(
                        timeZoneId);
                }
                catch (TimeZoneNotFoundException)
                {
                    await transaction.RollbackAsync(
                        CancellationToken.None);

                    return StatusCode(500, new
                    {
                        message = "The organization's timezone could not be found."
                    });
                }
                catch (InvalidTimeZoneException)
                {
                    await transaction.RollbackAsync(
                        CancellationToken.None);

                    return StatusCode(500, new
                    {
                        message = "The organization's timezone is invalid."
                    });
                }

                DateTime queueDate = TimeZoneInfo
                    .ConvertTimeFromUtc(DateTime.UtcNow, timeZone)
                    .Date;

                // 4. Prevent a customer from having another
                // active ticket for the same service.
                const string duplicateSql = """
                    SELECT TOP (1) TicketId
                    FROM dbo.Tickets WITH (UPDLOCK, HOLDLOCK)
                    WHERE CustomerId = @CustomerId
                      AND ServiceId = @ServiceId
                      AND Status IN ('WAITING', 'CALLED');
                    """;

                await using (var command = new SqlCommand(
                    duplicateSql, connection, transaction))
                {
                    command.Parameters.Add(
                        "@CustomerId", SqlDbType.Int).Value = customerId;

                    command.Parameters.Add(
                        "@ServiceId", SqlDbType.Int).Value = request.ServiceId;

                    var existingTicket = await command.ExecuteScalarAsync(
                        cancellationToken);

                    if (existingTicket != null)
                    {
                        await transaction.RollbackAsync(
                            CancellationToken.None);

                        return Conflict(new
                        {
                            message = "You already have an active ticket for this service."
                        });
                    }
                }

                // 5. Find the shortest OPEN queue in the selected branch.
                // The transaction and locks prevent concurrent joins
                // from selecting the same queue without serialization.
                const string queueSql = """
                    SELECT TOP (1)
                        q.QueueId,
                        c.CounterId,
                        COUNT(t.TicketId) AS WaitingTickets
                    FROM dbo.Queues q WITH (UPDLOCK, HOLDLOCK)
                    INNER JOIN dbo.Counters c
                        ON c.CounterId = q.CounterId
                    INNER JOIN dbo.Branches b
                        ON b.BranchId = c.BranchId
                    INNER JOIN dbo.Services s
                        ON s.ServiceId = q.ServiceId
                    LEFT JOIN dbo.Tickets t
                        ON t.QueueId = q.QueueId
                       AND t.Status = 'WAITING'
                    WHERE q.QueueDate = @QueueDate
                      AND q.QueueStatus = 'OPEN'
                      AND c.BranchId = @BranchId
                      AND c.ServiceId = @ServiceId
                      AND c.IsActive = 1
                      AND b.IsActive = 1
                      AND s.IsActive = 1
                    GROUP BY
                        q.QueueId,
                        q.CreatedAt,
                        c.CounterId
                    ORDER BY
                        COUNT(t.TicketId) ASC,
                        q.CreatedAt ASC,
                        c.CounterId ASC;
                    """;

                int? queueId = null;
                int? counterId = null;

                await using (var command = new SqlCommand(
                    queueSql, connection, transaction))
                {
                    command.Parameters.Add(
                        "@QueueDate", SqlDbType.Date).Value = queueDate;

                    command.Parameters.Add(
                        "@BranchId", SqlDbType.Int).Value = request.BranchId;

                    command.Parameters.Add(
                        "@ServiceId", SqlDbType.Int).Value = request.ServiceId;

                    await using var reader = await command.ExecuteReaderAsync(
                        cancellationToken);

                    if (await reader.ReadAsync(cancellationToken))
                    {
                        queueId = reader.GetInt32(
                            reader.GetOrdinal("QueueId"));

                        counterId = reader.GetInt32(
                            reader.GetOrdinal("CounterId"));
                    }
                }

                if (!queueId.HasValue)
                {
                    await transaction.RollbackAsync(
                        CancellationToken.None);

                    return Conflict(new
                    {
                        message = "There is no open queue for this service at the selected branch today. Please try again when the queue has started."
                    });
                }

                // 6. Generate the next position.
                const string positionSql = """
                    SELECT ISNULL(MAX(QueuePosition), 0) + 1
                    FROM dbo.Tickets WITH (UPDLOCK, HOLDLOCK)
                    WHERE QueueId = @QueueId;
                    """;

                int queuePosition;

                await using (var command = new SqlCommand(
                    positionSql, connection, transaction))
                {
                    command.Parameters.Add(
                        "@QueueId", SqlDbType.Int).Value = queueId.Value;

                    queuePosition = Convert.ToInt32(
                        await command.ExecuteScalarAsync(cancellationToken));
                }

                // 7. Generate a ticket number within this queue.
                string ticketNumber = $"T{queuePosition:D3}";

                // 8. Insert the ticket.
                const string insertSql = """
                    INSERT INTO dbo.Tickets
                    (
                        TicketNumber,
                        QueuePosition,
                        QueueId,
                        ServiceId,
                        CustomerId,
                        Status,
                        JoinMethod
                    )
                    OUTPUT
                        INSERTED.TicketId,
                        INSERTED.CreatedAt
                    VALUES
                    (
                        @TicketNumber,
                        @QueuePosition,
                        @QueueId,
                        @ServiceId,
                        @CustomerId,
                        'WAITING',
                        @JoinMethod
                    );
                    """;

                int ticketId;
                DateTime createdAt;

                await using (var command = new SqlCommand(
                    insertSql, connection, transaction))
                {
                    command.Parameters.Add(
                        "@TicketNumber", SqlDbType.NVarChar, 30).Value =
                        ticketNumber;

                    command.Parameters.Add(
                        "@QueuePosition", SqlDbType.Int).Value =
                        queuePosition;

                    command.Parameters.Add(
                        "@QueueId", SqlDbType.Int).Value =
                        queueId.Value;

                    command.Parameters.Add(
                        "@ServiceId", SqlDbType.Int).Value =
                        request.ServiceId;

                    command.Parameters.Add(
                        "@CustomerId", SqlDbType.Int).Value =
                        customerId;

                    command.Parameters.Add(
                        "@JoinMethod", SqlDbType.NVarChar, 10).Value =
                        joinMethod;

                    await using var reader = await command.ExecuteReaderAsync(
                        cancellationToken);

                    await reader.ReadAsync(cancellationToken);

                    ticketId = reader.GetInt32(
                        reader.GetOrdinal("TicketId"));

                    createdAt = reader.GetDateTime(
                        reader.GetOrdinal("CreatedAt"));
                }

                // 9. Calculate how many WAITING tickets are ahead.
                const string aheadSql = """
                    SELECT COUNT(*)
                    FROM dbo.Tickets
                    WHERE QueueId = @QueueId
                      AND Status = 'WAITING'
                      AND QueuePosition < @QueuePosition;
                    """;

                int waitingAhead;

                await using (var command = new SqlCommand(
                    aheadSql, connection, transaction))
                {
                    command.Parameters.Add(
                        "@QueueId", SqlDbType.Int).Value = queueId.Value;

                    command.Parameters.Add(
                        "@QueuePosition", SqlDbType.Int).Value =
                        queuePosition;

                    waitingAhead = Convert.ToInt32(
                        await command.ExecuteScalarAsync(cancellationToken));
                }

                await transaction.CommitAsync(cancellationToken);

                // 10. Broadcast the updated public branch display.
                // The database transaction has already committed.
                try
                {
                    await _displayBroadcaster.BroadcastBranchDisplayAsync(
                        request.BranchId,
                        CancellationToken.None);
                }
                catch (Exception notificationException)
                {
                    _logger.LogError(
                        notificationException,
                        "Ticket {TicketId} was created, but the branch {BranchId} display notification failed.",
                        ticketId,
                        request.BranchId);
                }

                // 11. Send a private notification to the customer.
                try
                {
                    await _customerNotificationBroadcaster.SendTicketUpdatedAsync(
                        customerId,
                        ticketId,
                        ticketNumber,
                        "WAITING",
                        queuePosition,
                        queueId.Value,
                        CancellationToken.None);
                }
                catch (Exception notificationException)
                {
                    _logger.LogError(
                        notificationException,
                        "Ticket {TicketId} was created, but its private customer notification failed.",
                        ticketId);
                }


                return Created(
                    $"/api/customer/tickets/{ticketId}",
                    new
                    {
                        message = "You have successfully joined the queue.",
                        ticket = new
                        {
                            ticketId,
                            ticketNumber,
                            queueId = queueId.Value,
                            counterId = counterId!.Value,
                            serviceId = request.ServiceId,
                            branchId = request.BranchId,
                            queuePosition,
                            waitingAhead,
                            status = "WAITING",
                            joinMethod,
                            createdAt
                        }
                    });
            }
            catch
            {
                try
                {
                    if (transaction.Connection != null)
                    {
                        await transaction.RollbackAsync(
                            CancellationToken.None);
                    }
                }
                catch
                {
                    // Preserve the original exception.
                }

                throw;
            }
        }
        catch (SqlException ex) when (
            ex.Number == 2601 || ex.Number == 2627)
        {
            return Conflict(new
            {
                message = "An active ticket already exists for this service, or the queue position was concurrently assigned. Refresh and try again."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error joining queue for customer {CustomerId}",
                customerId);

            return StatusCode(500, new
            {
                message = "An unexpected error occurred while joining the queue."
            });
        }
    }


    // PATCH: api/customer/tickets/{ticketId}/cancel
    [HttpPatch("{ticketId:int}/cancel")]
    public async Task<IActionResult> CancelTicket(
        int ticketId,
        CancellationToken cancellationToken)
    {
        if (ticketId <= 0)
        {
            return BadRequest(new
            {
                message = "Invalid ticket ID."
            });
        }

        if (!TryGetCustomerId(out int customerId))
        {
            return Unauthorized(new
            {
                message = "Customer identity is missing from your access token."
            });
        }

        try
        {
            int queueId;
            int branchId;
            string ticketNumber;
            int queuePosition;

            await using var connection =
                _connectionFactory.CreateConnection();

            await connection.OpenAsync(cancellationToken);

            await using var transaction =
                (SqlTransaction)await connection.BeginTransactionAsync(
                    IsolationLevel.ReadCommitted,
                    cancellationToken);

            try
            {
                // 1. Cancel only if this ticket belongs to the customer
                // and is still WAITING.
                const string cancelSql = """
                UPDATE dbo.Tickets
                SET Status = 'CANCELLED'
                OUTPUT INSERTED.QueueId
                WHERE TicketId = @TicketId
                  AND CustomerId = @CustomerId
                  AND Status = 'WAITING';
                """;

                await using (var command = new SqlCommand(
                    cancelSql, connection, transaction))
                {
                    command.Parameters.Add(
                        "@TicketId", SqlDbType.Int).Value = ticketId;

                    command.Parameters.Add(
                        "@CustomerId", SqlDbType.Int).Value = customerId;

                    var result = await command.ExecuteScalarAsync(
                        cancellationToken);

                    if (result == null)
                    {
                        // Determine whether the ticket does not exist
                        // or is no longer eligible for cancellation.
                        const string checkSql = """
                        SELECT Status
                        FROM dbo.Tickets
                        WHERE TicketId = @TicketId
                          AND CustomerId = @CustomerId;
                        """;

                        await using var checkCommand = new SqlCommand(
                            checkSql, connection, transaction);

                        checkCommand.Parameters.Add(
                            "@TicketId", SqlDbType.Int).Value = ticketId;

                        checkCommand.Parameters.Add(
                            "@CustomerId", SqlDbType.Int).Value = customerId;

                        var statusResult =
                            await checkCommand.ExecuteScalarAsync(
                                cancellationToken);

                        await transaction.RollbackAsync(
                            CancellationToken.None);

                        if (statusResult == null)
                        {
                            return NotFound(new
                            {
                                message = "Ticket not found."
                            });
                        }

                        return Conflict(new
                        {
                            message = "This ticket can no longer be cancelled.",
                            currentStatus = statusResult.ToString()
                        });
                    }

                    queueId = Convert.ToInt32(result);
                }

                // 2. Resolve the branch and retrieve ticket information.
                // BranchId is resolved through the queue and counter.
                const string branchSql = """
SELECT
    c.BranchId,
    t.TicketNumber,
    t.QueuePosition
FROM dbo.Tickets t
INNER JOIN dbo.Queues q
    ON q.QueueId = t.QueueId
INNER JOIN dbo.Counters c
    ON c.CounterId = q.CounterId
WHERE t.TicketId = @TicketId
  AND t.CustomerId = @CustomerId
  AND q.QueueId = @QueueId;
""";

                await using (var command = new SqlCommand(
                    branchSql, connection, transaction))
                {
                    command.Parameters.Add(
                        "@TicketId", SqlDbType.Int).Value = ticketId;

                    command.Parameters.Add(
                        "@CustomerId", SqlDbType.Int).Value = customerId;

                    command.Parameters.Add(
                        "@QueueId", SqlDbType.Int).Value = queueId;

                    await using var reader =
                        await command.ExecuteReaderAsync(cancellationToken);

                    if (!await reader.ReadAsync(cancellationToken))
                    {
                        throw new InvalidOperationException(
                            "Could not retrieve information for the cancelled ticket.");
                    }

                    branchId = reader.GetInt32(0);
                    ticketNumber = reader.GetString(1);
                    queuePosition = reader.GetInt32(2);
                }

                // 3. Commit before sending SignalR notifications.
                await transaction.CommitAsync(cancellationToken);
            }
            catch
            {
                try
                {
                    if (transaction.Connection != null)
                    {
                        await transaction.RollbackAsync(
                            CancellationToken.None);
                    }
                }
                catch
                {
                    // Preserve the original exception.
                }

                throw;
            }

            // 4. Refresh the public branch display.
            // A notification failure must not undo a committed cancellation.
            try
            {
                await _displayBroadcaster.BroadcastBranchDisplayAsync(
                    branchId,
                    cancellationToken);
            }
            catch (Exception notificationException)
            {
                _logger.LogError(
                    notificationException,
                    "Ticket {TicketId} was cancelled, but branch {BranchId} display notification failed.",
                    ticketId,
                    branchId);
            }

            // 5. Notify the customer privately that their ticket was cancelled.
            // The database transaction has already committed.
            try
            {
                await _customerNotificationBroadcaster.SendTicketUpdatedAsync(
                    customerId,
                    ticketId,
                    ticketNumber,
                    "CANCELLED",
                    queuePosition,
                    queueId,
                    CancellationToken.None);
            }
            catch (Exception notificationException)
            {
                _logger.LogError(
                    notificationException,
                    "Ticket {TicketId} was cancelled, but its private customer notification failed.",
                    ticketId);
            }

            return Ok(new
            {
                message = "Your ticket has been cancelled successfully.",
                ticketId,
                status = "CANCELLED"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error cancelling ticket {TicketId} for customer {CustomerId}.",
                ticketId,
                customerId);

            return StatusCode(500, new
            {
                message = "An unexpected error occurred while cancelling your ticket."
            });
        }
    }


    // GET: api/customer/tickets
    [HttpGet]
    public async Task<IActionResult> GetMyTickets(
        CancellationToken cancellationToken)
    {
        return await GetTickets(null, cancellationToken);
    }

    // GET: api/customer/tickets/{ticketId}
    [HttpGet("{ticketId:int}")]
    public async Task<IActionResult> GetMyTicket(
        int ticketId,
        CancellationToken cancellationToken)
    {
        if (ticketId <= 0)
        {
            return BadRequest(new
            {
                message = "Invalid ticket ID."
            });
        }

        return await GetTickets(ticketId, cancellationToken);
    }

    private async Task<IActionResult> GetTickets(
        int? ticketId,
        CancellationToken cancellationToken)
    {
        if (!TryGetCustomerId(out int customerId))
        {
            return Unauthorized(new
            {
                message = "Customer identity is missing from your access token."
            });
        }

        const string sql = """
            SELECT
                t.TicketId,
                t.TicketNumber,
                t.QueuePosition,
                t.Status AS TicketStatus,
                t.JoinMethod,
                t.CreatedAt,
                t.CalledAt,
                t.CompletedAt,

                q.QueueId,
                q.QueueDate,
                q.QueueStatus,

                b.BranchId,
                b.BranchName,

                s.ServiceId,
                s.ServiceName,

                c.CounterId,
                c.CounterName,
                c.CounterNumber,

                (
                    SELECT COUNT(*)
                    FROM dbo.Tickets waiting
                    WHERE waiting.QueueId = q.QueueId
                      AND waiting.Status = 'WAITING'
                ) AS WaitingTickets,

                (
                    SELECT COUNT(*)
                    FROM dbo.Tickets waiting
                    WHERE waiting.QueueId = q.QueueId
                      AND waiting.Status = 'WAITING'
                      AND waiting.QueuePosition < t.QueuePosition
                ) AS WaitingAhead,

                (
                    SELECT COUNT(*)
                    FROM dbo.Tickets called
                    WHERE called.QueueId = q.QueueId
                      AND called.Status = 'CALLED'
                ) AS CalledTickets,

                (
                    SELECT TOP (1) currentTicket.TicketNumber
                    FROM dbo.Tickets currentTicket
                    WHERE currentTicket.QueueId = q.QueueId
                      AND currentTicket.Status = 'CALLED'
                    ORDER BY currentTicket.CalledAt, currentTicket.TicketId
                ) AS CurrentTicketNumber

            FROM dbo.Tickets t
            INNER JOIN dbo.Queues q
                ON q.QueueId = t.QueueId
               AND q.ServiceId = t.ServiceId
            INNER JOIN dbo.Counters c
                ON c.CounterId = q.CounterId
            INNER JOIN dbo.Branches b
                ON b.BranchId = c.BranchId
            INNER JOIN dbo.Services s
                ON s.ServiceId = t.ServiceId

            WHERE t.CustomerId = @CustomerId
              AND (@TicketId IS NULL OR t.TicketId = @TicketId)

            ORDER BY t.CreatedAt DESC, t.TicketId DESC;
            """;

        try
        {
            await using var connection =
                _connectionFactory.CreateConnection();

            await connection.OpenAsync(cancellationToken);

            await using var command = new SqlCommand(sql, connection);

            command.Parameters.Add(
                "@CustomerId", SqlDbType.Int).Value = customerId;

            command.Parameters.Add(
                "@TicketId", SqlDbType.Int).Value =
                ticketId.HasValue ? ticketId.Value : DBNull.Value;

            var tickets = new List<object>();

            await using var reader = await command.ExecuteReaderAsync(
                cancellationToken);

            while (await reader.ReadAsync(cancellationToken))
            {
                tickets.Add(new
                {
                    ticketId = reader.GetInt32(
                        reader.GetOrdinal("TicketId")),

                    ticketNumber = reader.GetString(
                        reader.GetOrdinal("TicketNumber")),

                    queuePosition = reader.GetInt32(
                        reader.GetOrdinal("QueuePosition")),

                    ticketStatus = reader.GetString(
                        reader.GetOrdinal("TicketStatus")),

                    joinMethod = reader.GetString(
                        reader.GetOrdinal("JoinMethod")),

                    createdAt = reader.GetDateTime(
                        reader.GetOrdinal("CreatedAt")),

                    calledAt = reader.IsDBNull(
                        reader.GetOrdinal("CalledAt"))
                        ? (DateTime?)null
                        : reader.GetDateTime(
                            reader.GetOrdinal("CalledAt")),

                    completedAt = reader.IsDBNull(
                        reader.GetOrdinal("CompletedAt"))
                        ? (DateTime?)null
                        : reader.GetDateTime(
                            reader.GetOrdinal("CompletedAt")),

                    queue = new
                    {
                        queueId = reader.GetInt32(
                            reader.GetOrdinal("QueueId")),

                        queueDate = reader.GetDateTime(
                            reader.GetOrdinal("QueueDate")),

                        queueStatus = reader.GetString(
                            reader.GetOrdinal("QueueStatus")),

                        waitingTickets = reader.GetInt32(
                            reader.GetOrdinal("WaitingTickets")),

                        waitingAhead = reader.GetInt32(
                            reader.GetOrdinal("WaitingAhead")),

                        calledTickets = reader.GetInt32(
                            reader.GetOrdinal("CalledTickets")),

                        currentTicketNumber = reader.IsDBNull(
                            reader.GetOrdinal("CurrentTicketNumber"))
                            ? null
                            : reader.GetString(
                                reader.GetOrdinal("CurrentTicketNumber"))
                    },

                    branch = new
                    {
                        branchId = reader.GetInt32(
                            reader.GetOrdinal("BranchId")),

                        branchName = reader.GetString(
                            reader.GetOrdinal("BranchName"))
                    },

                    service = new
                    {
                        serviceId = reader.GetInt32(
                            reader.GetOrdinal("ServiceId")),

                        serviceName = reader.GetString(
                            reader.GetOrdinal("ServiceName"))
                    },

                    counter = new
                    {
                        counterId = reader.GetInt32(
                            reader.GetOrdinal("CounterId")),

                        counterName = reader.GetString(
                            reader.GetOrdinal("CounterName")),

                        counterNumber = reader.GetInt32(
                            reader.GetOrdinal("CounterNumber"))
                    }
                });
            }

            if (ticketId.HasValue)
            {
                if (tickets.Count == 0)
                {
                    return NotFound(new
                    {
                        message = "Ticket not found."
                    });
                }

                return Ok(tickets[0]);
            }

            return Ok(new
            {
                totalTickets = tickets.Count,
                tickets
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error retrieving tickets for customer {CustomerId}",
                customerId);

            return StatusCode(500, new
            {
                message = "An unexpected error occurred while retrieving your tickets."
            });
        }
    }
}
