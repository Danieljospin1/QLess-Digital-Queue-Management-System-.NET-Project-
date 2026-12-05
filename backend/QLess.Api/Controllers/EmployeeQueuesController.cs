
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using QLess.Api.Data;
using QLess.Api.DTOs.Employee;
using QLess.Api.Services;
using System;
using System.Data;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;

namespace QLess.Api.Controllers;

[ApiController]
[Authorize(Roles = "EMPLOYEE")]
[Route("api/employee/queue")]
public class EmployeeQueuesController : ControllerBase
{
    private readonly DbConnectionFactory _dbConnectionFactory;
    private readonly ILogger<EmployeeQueuesController> _logger;
    private readonly QueueDisplayBroadcaster _queueDisplayBroadcaster;
    private readonly CustomerNotificationBroadcaster _customerNotificationBroadcaster;

    public EmployeeQueuesController(
        DbConnectionFactory dbConnectionFactory,
        ILogger<EmployeeQueuesController> logger,
        QueueDisplayBroadcaster queueDisplayBroadcaster,
        CustomerNotificationBroadcaster customerNotificationBroadcaster
        )
    {
        _dbConnectionFactory = dbConnectionFactory;
        _logger = logger;
        _queueDisplayBroadcaster = queueDisplayBroadcaster;
        _customerNotificationBroadcaster = customerNotificationBroadcaster;
    }

    // GET: api/employee/queue/current
    [HttpGet("current")]
    public async Task<IActionResult> GetCurrentQueue(
        CancellationToken cancellationToken)
    {
        if (!int.TryParse(
            User.FindFirst("sub")?.Value,
            out int employeeId))
        {
            return Forbid();
        }

        try
        {
            await using var connection =
                _dbConnectionFactory.CreateConnection();

            await connection.OpenAsync(cancellationToken);

            // Retrieve the employee's assigned counter and
            // organization's timezone from trusted database records.
            const string assignmentSql = """
                SELECT
                    o.TimeZoneId,
                    c.CounterId,
                    c.CounterName,
                    c.CounterNumber,
                    c.IsActive AS CounterIsActive,
                    s.ServiceId,
                    s.ServiceName,
                    s.IsActive AS ServiceIsActive
                FROM dbo.Users u
                INNER JOIN dbo.Organizations o
                    ON o.OrganizationId = u.OrganizationId
                INNER JOIN dbo.Branches b
                    ON b.BranchId = u.BranchId
                   AND b.OrganizationId = u.OrganizationId
                INNER JOIN dbo.Counters c
                    ON c.AssignedStaffId = u.UserId
                   AND c.BranchId = u.BranchId
                INNER JOIN dbo.Services s
                    ON s.ServiceId = c.ServiceId
                   AND s.OrganizationId = u.OrganizationId
                WHERE u.UserId = @EmployeeId
                  AND u.Role = 'EMPLOYEE'
                  AND u.IsActive = 1;
                """;

            int counterId;
            string counterName;
            int counterNumber;
            int serviceId;
            string serviceName;
            string timeZoneId;
            bool counterIsActive;
            bool serviceIsActive;

            await using (var command = new SqlCommand(
                assignmentSql,
                connection))
            {
                command.Parameters.Add(
                    "@EmployeeId",
                    SqlDbType.Int).Value = employeeId;

                await using var reader =
                    await command.ExecuteReaderAsync(
                        cancellationToken);

                if (!await reader.ReadAsync(cancellationToken))
                {
                    return Conflict(new
                    {
                        message = "You do not have an assigned counter. Contact your administrator."
                    });
                }

                timeZoneId = reader.GetString(
                    reader.GetOrdinal("TimeZoneId"));

                counterId = reader.GetInt32(
                    reader.GetOrdinal("CounterId"));

                counterName = reader.GetString(
                    reader.GetOrdinal("CounterName"));

                counterNumber = reader.GetInt32(
                    reader.GetOrdinal("CounterNumber"));

                counterIsActive = reader.GetBoolean(
                    reader.GetOrdinal("CounterIsActive"));

                serviceId = reader.GetInt32(
                    reader.GetOrdinal("ServiceId"));

                serviceName = reader.GetString(
                    reader.GetOrdinal("ServiceName"));

                serviceIsActive = reader.GetBoolean(
                    reader.GetOrdinal("ServiceIsActive"));
            }

            // Calculate today's date using the organization's
            // timezone rather than the server's UTC date.
            TimeZoneInfo timeZone;

            try
            {
                timeZone = TimeZoneInfo.FindSystemTimeZoneById(
                    timeZoneId);
            }
            catch (TimeZoneNotFoundException)
            {
                _logger.LogError(
                    "Unknown timezone {TimeZoneId} for employee {EmployeeId}.",
                    timeZoneId,
                    employeeId);

                return StatusCode(500, new
                {
                    message = "The organization's timezone is not configured correctly."
                });
            }
            catch (InvalidTimeZoneException)
            {
                _logger.LogError(
                    "Invalid timezone {TimeZoneId} for employee {EmployeeId}.",
                    timeZoneId,
                    employeeId);

                return StatusCode(500, new
                {
                    message = "The organization's timezone is not configured correctly."
                });
            }

            DateTime localDate = TimeZoneInfo
                .ConvertTimeFromUtc(DateTime.UtcNow, timeZone)
                .Date;

            var response = new EmployeeCurrentQueueResponse
            {
                CounterId = counterId,
                CounterName = counterName,
                CounterNumber = counterNumber,
                ServiceId = serviceId,
                ServiceName = serviceName,
                HasQueueToday = false
            };

            const string queueSql = """
                SELECT
                    q.QueueId,
                    q.QueueDate,
                    q.QueueStatus,

                    COUNT(t.TicketId) AS TotalTickets,

                    SUM(CASE
                        WHEN t.Status = 'WAITING' THEN 1
                        ELSE 0
                    END) AS WaitingTickets,

                    SUM(CASE
                        WHEN t.Status = 'CALLED' THEN 1
                        ELSE 0
                    END) AS CalledTickets,

                    SUM(CASE
                        WHEN t.Status = 'SERVED' THEN 1
                        ELSE 0
                    END) AS CompletedTickets,

                    SUM(CASE
                        WHEN t.Status = 'SKIPPED' THEN 1
                        ELSE 0
                    END) AS SkippedTickets,

                    SUM(CASE
                        WHEN t.Status = 'CANCELLED' THEN 1
                        ELSE 0
                    END) AS CancelledTickets

                FROM dbo.Queues q

                LEFT JOIN dbo.Tickets t
                    ON t.QueueId = q.QueueId

                WHERE q.CounterId = @CounterId
                  AND q.QueueDate = @QueueDate

                GROUP BY
                    q.QueueId,
                    q.QueueDate,
                    q.QueueStatus;
                """;

            await using (var command = new SqlCommand(
                queueSql,
                connection))
            {
                command.Parameters.Add(
                    "@CounterId",
                    SqlDbType.Int).Value = counterId;

                command.Parameters.Add(
                    "@QueueDate",
                    SqlDbType.Date).Value = localDate;

                await using var reader =
                    await command.ExecuteReaderAsync(
                        cancellationToken);

                if (await reader.ReadAsync(cancellationToken))
                {
                    response.HasQueueToday = true;

                    response.QueueId = reader.GetInt32(
                        reader.GetOrdinal("QueueId"));

                    response.QueueDate = reader.GetDateTime(
                        reader.GetOrdinal("QueueDate"));

                    response.QueueStatus = reader.GetString(
                        reader.GetOrdinal("QueueStatus"));

                    response.TotalTickets = reader.GetInt32(
                        reader.GetOrdinal("TotalTickets"));

                    response.WaitingTickets = reader.GetInt32(
                        reader.GetOrdinal("WaitingTickets"));

                    response.CalledTickets = reader.GetInt32(
                        reader.GetOrdinal("CalledTickets"));

                    response.CompletedTickets = reader.GetInt32(
                        reader.GetOrdinal("CompletedTickets"));

                    response.SkippedTickets = reader.GetInt32(
                        reader.GetOrdinal("SkippedTickets"));

                    response.CancelledTickets = reader.GetInt32(
                        reader.GetOrdinal("CancelledTickets"));
                }
            }

            return Ok(new
            {
                counterIsActive,
                serviceIsActive,
                queue = response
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
                "Error retrieving current queue for employee {EmployeeId}.",
                employeeId);

            return StatusCode(500, new
            {
                message = "An error occurred while retrieving the current queue."
            });
        }
    }


    [HttpPost("start")]
    public async Task<IActionResult> StartQueue(CancellationToken cancellationToken)
    {
        var userIdClaim = User.FindFirstValue("sub");

        if (!int.TryParse(userIdClaim, out int employeeId))
        {
            return Unauthorized(new
            {
                message = "Invalid employee identity."
            });
        }

        await using var connection = _dbConnectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var transaction = await connection.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken
        );

        try
        {
            // 1. Find the employee's assigned counter and validate eligibility.
            const string assignmentSql = """
            SELECT
                u.UserId,
                o.TimeZoneId,
                b.BranchId,
            c.CounterId,
                c.CounterName,
                c.CounterNumber,
                s.ServiceId,
                s.ServiceName
            FROM dbo.Users u WITH (UPDLOCK, HOLDLOCK)
            INNER JOIN dbo.Branches b WITH (UPDLOCK, HOLDLOCK)
                ON b.BranchId = u.BranchId
                AND b.OrganizationId = u.OrganizationId
            INNER JOIN dbo.Counters c WITH (UPDLOCK, HOLDLOCK)
                ON c.AssignedStaffId = u.UserId
                AND c.BranchId = b.BranchId
            INNER JOIN dbo.Services s WITH (UPDLOCK, HOLDLOCK)
                ON s.ServiceId = c.ServiceId
                AND s.OrganizationId = u.OrganizationId
            INNER JOIN dbo.Organizations o
                ON o.OrganizationId = u.OrganizationId
            INNER JOIN dbo.EmployeeServices es WITH (UPDLOCK, HOLDLOCK)
                ON es.EmployeeUserId = u.UserId
                AND es.ServiceId = s.ServiceId
                AND es.OrganizationId = u.OrganizationId
                AND es.BranchId = b.BranchId
            WHERE
                u.UserId = @EmployeeId
                AND u.Role = 'EMPLOYEE'
                AND u.IsActive = 1
                AND b.IsActive = 1
                AND c.IsActive = 1
                AND s.IsActive = 1;
            """;

            int branchId = 0;
            int counterId = 0;
            string counterName = string.Empty;
            int counterNumber = 0;
            int serviceId = 0;
            string serviceName = string.Empty;
            string timeZoneId = string.Empty;

            bool assignmentFound = false;

            await using (var command = new SqlCommand(
                assignmentSql, connection, (SqlTransaction)transaction))
            {
                command.Parameters.Add("@EmployeeId", SqlDbType.Int).Value = employeeId;

                await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
                {
                    if (await reader.ReadAsync(cancellationToken))
                    {
                        assignmentFound = true;

                        counterId = reader.GetInt32(reader.GetOrdinal("CounterId"));
                        counterName = reader.GetString(reader.GetOrdinal("CounterName"));
                        counterNumber = reader.GetInt32(reader.GetOrdinal("CounterNumber"));

                        serviceId = reader.GetInt32(reader.GetOrdinal("ServiceId"));
                        serviceName = reader.GetString(reader.GetOrdinal("ServiceName"));

                        timeZoneId = reader.GetString(reader.GetOrdinal("TimeZoneId"));
                        branchId = reader.GetInt32(reader.GetOrdinal("BranchId"));
                    }
                }
            }

            // The reader is now disposed. It is safe to roll back.
            if (!assignmentFound)
            {
                await transaction.RollbackAsync(CancellationToken.None);

                return Conflict(new
                {
                    message = "You cannot start a queue. Ensure your account, branch, counter, and service are active and correctly assigned."
                });
            }

            // 2. Calculate the current date in the organization's timezone.
            TimeZoneInfo timeZone;

            try
            {
                timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
            }
            catch (TimeZoneNotFoundException)
            {
                await transaction.RollbackAsync(CancellationToken.None);

                return StatusCode(500, new
                {
                    message = "The organization's configured timezone could not be found."
                });
            }
            catch (InvalidTimeZoneException)
            {
                await transaction.RollbackAsync(CancellationToken.None);

                return StatusCode(500, new
                {
                    message = "The organization's configured timezone is invalid."
                });
            }

            DateTime queueDate = TimeZoneInfo
                .ConvertTimeFromUtc(DateTime.UtcNow, timeZone)
                .Date;

            // 3. Check whether this counter already has a queue today.
            const string existingQueueSql = """
            SELECT QueueId, QueueStatus
            FROM dbo.Queues WITH (UPDLOCK, HOLDLOCK)
            WHERE CounterId = @CounterId
              AND QueueDate = @QueueDate;
            """;

            int? existingQueueId = null;
            string? existingQueueStatus = null;

            await using (var command = new SqlCommand(
                existingQueueSql, connection, (SqlTransaction)transaction))
            {
                command.Parameters.Add("@CounterId", SqlDbType.Int).Value = counterId;
                command.Parameters.Add("@QueueDate", SqlDbType.Date).Value = queueDate;

                await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
                {
                    if (await reader.ReadAsync(cancellationToken))
                    {
                        existingQueueId = reader.GetInt32(reader.GetOrdinal("QueueId"));
                        existingQueueStatus = reader.GetString(reader.GetOrdinal("QueueStatus"));
                    }
                }
            }

            // The reader is now disposed.
            // 4. Return the existing queue if one already exists.
            if (existingQueueId.HasValue)
            {
                await transaction.CommitAsync(cancellationToken);

                return Ok(new EmployeeQueueActionResponse
                {
                    QueueId = existingQueueId.Value,
                    CounterId = counterId,
                    CounterName = counterName,
                    CounterNumber = counterNumber,
                    ServiceId = serviceId,
                    ServiceName = serviceName,
                    QueueDate = queueDate,
                    QueueStatus = existingQueueStatus!,
                    AlreadyExisted = true
                });
            }

            // 5. Create today's queue.
            const string insertQueueSql = """
            INSERT INTO dbo.Queues
            (
                CounterId,
                ServiceId,
                QueueDate,
                QueueStatus
            )
            OUTPUT INSERTED.QueueId
            VALUES
            (
                @CounterId,
                @ServiceId,
                @QueueDate,
                'OPEN'
            );
            """;

            int queueId;

            await using (var command = new SqlCommand(
                insertQueueSql, connection, (SqlTransaction)transaction))
            {
                command.Parameters.Add("@CounterId", SqlDbType.Int).Value = counterId;
                command.Parameters.Add("@ServiceId", SqlDbType.Int).Value = serviceId;
                command.Parameters.Add("@QueueDate", SqlDbType.Date).Value = queueDate;

                queueId = Convert.ToInt32(
                    await command.ExecuteScalarAsync(cancellationToken)
                );
            }

            await transaction.CommitAsync(cancellationToken);

            await TryBroadcastBranchDisplayAsync(branchId);

            return Created(
                "/api/employee/queue/current",
                new EmployeeQueueActionResponse
                {
                    QueueId = queueId,
                    CounterId = counterId,
                    CounterName = counterName,
                    CounterNumber = counterNumber,
                    ServiceId = serviceId,
                    ServiceName = serviceName,
                    QueueDate = queueDate,
                    QueueStatus = "OPEN",
                    AlreadyExisted = false
                }
            );
        }
        catch
        {
            if (transaction.Connection != null)
            {
                await transaction.RollbackAsync(CancellationToken.None);
            }

            throw;
        }
    }


    // PATCH: api/employee/queue/pause
    [HttpPatch("pause")]
    public async Task<IActionResult> PauseQueue(CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue("sub"), out int employeeId))
        {
            return Unauthorized(new
            {
                message = "Invalid employee identity."
            });
        }

        await using var connection = _dbConnectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var transaction = await connection.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken
        );

        try
        {
            // 1. Resolve the employee's assigned counter and organization timezone.
            const string assignmentSql = """
            SELECT
                o.TimeZoneId,
                b.BranchId,
            c.CounterId,
                c.CounterName,
                c.CounterNumber,
                s.ServiceId,
                s.ServiceName
            FROM dbo.Users u WITH (UPDLOCK, HOLDLOCK)
            INNER JOIN dbo.Organizations o
                ON o.OrganizationId = u.OrganizationId
            INNER JOIN dbo.Branches b WITH (UPDLOCK, HOLDLOCK)
                ON b.BranchId = u.BranchId
                AND b.OrganizationId = u.OrganizationId
            INNER JOIN dbo.Counters c WITH (UPDLOCK, HOLDLOCK)
                ON c.AssignedStaffId = u.UserId
                AND c.BranchId = b.BranchId
            INNER JOIN dbo.Services s
                ON s.ServiceId = c.ServiceId
                AND s.OrganizationId = u.OrganizationId
            INNER JOIN dbo.EmployeeServices es WITH (UPDLOCK, HOLDLOCK)
                ON es.EmployeeUserId = u.UserId
                AND es.ServiceId = s.ServiceId
                AND es.OrganizationId = u.OrganizationId
                AND es.BranchId = b.BranchId
            WHERE
                u.UserId = @EmployeeId
                AND u.Role = 'EMPLOYEE'
                AND u.IsActive = 1
                AND b.IsActive = 1
                AND c.IsActive = 1
                AND s.IsActive = 1;
            """;

            int branchId = 0;

            int counterId = 0;
            string counterName = string.Empty;
            int counterNumber = 0;
            int serviceId = 0;
            string serviceName = string.Empty;
            string timeZoneId = string.Empty;

            bool assignmentFound = false;

            await using (var command = new SqlCommand(
                assignmentSql,
                connection,
                (SqlTransaction)transaction))
            {
                command.Parameters.Add("@EmployeeId", SqlDbType.Int).Value = employeeId;

                await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
                {
                    if (await reader.ReadAsync(cancellationToken))
                    {
                        assignmentFound = true;

                        timeZoneId = reader.GetString(reader.GetOrdinal("TimeZoneId"));

                        branchId = reader.GetInt32(
                            reader.GetOrdinal("BranchId"));

                        counterId = reader.GetInt32(reader.GetOrdinal("CounterId"));
                        counterName = reader.GetString(reader.GetOrdinal("CounterName"));
                        counterNumber = reader.GetInt32(reader.GetOrdinal("CounterNumber"));

                        serviceId = reader.GetInt32(reader.GetOrdinal("ServiceId"));
                        serviceName = reader.GetString(reader.GetOrdinal("ServiceName"));
                    }
                }
            }

            // The reader is disposed before any transaction operation.
            if (!assignmentFound)
            {
                await transaction.RollbackAsync(CancellationToken.None);

                return Conflict(new
                {
                    message = "You do not have a valid assigned counter."
                });
            }

            // 2. Calculate today's date using the organization's timezone.
            TimeZoneInfo timeZone;

            try
            {
                timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
            }
            catch (TimeZoneNotFoundException)
            {
                await transaction.RollbackAsync(CancellationToken.None);

                return StatusCode(500, new
                {
                    message = "The organization's configured timezone could not be found."
                });
            }
            catch (InvalidTimeZoneException)
            {
                await transaction.RollbackAsync(CancellationToken.None);

                return StatusCode(500, new
                {
                    message = "The organization's configured timezone is invalid."
                });
            }

            DateTime queueDate = TimeZoneInfo
                .ConvertTimeFromUtc(DateTime.UtcNow, timeZone)
                .Date;

            // 3. Retrieve and lock today's queue.
            const string queueSql = """
            SELECT QueueId, QueueStatus
            FROM dbo.Queues WITH (UPDLOCK, HOLDLOCK)
            WHERE CounterId = @CounterId
              AND QueueDate = @QueueDate;
            """;

            int? queueId = null;
            string? queueStatus = null;

            await using (var command = new SqlCommand(
                queueSql,
                connection,
                (SqlTransaction)transaction))
            {
                command.Parameters.Add("@CounterId", SqlDbType.Int).Value = counterId;
                command.Parameters.Add("@QueueDate", SqlDbType.Date).Value = queueDate;

                await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
                {
                    if (await reader.ReadAsync(cancellationToken))
                    {
                        queueId = reader.GetInt32(reader.GetOrdinal("QueueId"));
                        queueStatus = reader.GetString(reader.GetOrdinal("QueueStatus"));
                    }
                }
            }

            // The queue reader is now disposed.
            if (!queueId.HasValue)
            {
                await transaction.RollbackAsync(CancellationToken.None);

                return NotFound(new
                {
                    message = "There is no queue for your counter today."
                });
            }

            // 4. Only an OPEN queue can be paused.
            if (queueStatus != "OPEN")
            {
                await transaction.RollbackAsync(CancellationToken.None);

                return Conflict(new
                {
                    message = $"The queue cannot be paused because its current status is {queueStatus}."
                });
            }

            // 5. Change the queue status.
            const string updateSql = """
            UPDATE dbo.Queues
            SET QueueStatus = 'PAUSED'
            WHERE QueueId = @QueueId
              AND QueueStatus = 'OPEN';
            """;

            int affectedRows;

            await using (var command = new SqlCommand(
                updateSql,
                connection,
                (SqlTransaction)transaction))
            {
                command.Parameters.Add("@QueueId", SqlDbType.Int).Value = queueId.Value;

                affectedRows = await command.ExecuteNonQueryAsync(cancellationToken);
            }

            if (affectedRows != 1)
            {
                await transaction.RollbackAsync(CancellationToken.None);

                return Conflict(new
                {
                    message = "The queue status changed before it could be paused. Refresh and try again."
                });
            }

            await transaction.CommitAsync(cancellationToken);

            await TryBroadcastBranchDisplayAsync(branchId);

            return Ok(new
            {
                message = "Queue paused successfully.",
                queueId = queueId.Value,
                counterId,
                counterName,
                counterNumber,
                serviceId,
                serviceName,
                queueDate,
                queueStatus = "PAUSED"
            });
        }
        catch
        {
            // Preserve the original exception if rollback itself fails.
            try
            {
                if (transaction.Connection != null)
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                }
            }
            catch
            {
                // The original exception will be rethrown below.
            }

            throw;
        }
    }


    [HttpPatch("resume")]
    public async Task<IActionResult> ResumeQueue(
        CancellationToken cancellationToken)
    {
        if (!int.TryParse(
            User.FindFirstValue("sub"),
            out int employeeId))
        {
            return Unauthorized(new
            {
                message = "Invalid employee identity."
            });
        }

        await using var connection =
            _dbConnectionFactory.CreateConnection();

        await connection.OpenAsync(cancellationToken);

        await using var transaction =
            await connection.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        try
        {
            // 1. Resolve and validate the employee's assigned counter.
            const string assignmentSql = """
            SELECT
                o.TimeZoneId,
                b.BranchId,
            c.CounterId,
                c.CounterName,
                c.CounterNumber,
                s.ServiceId,
                s.ServiceName
            FROM dbo.Users u WITH (UPDLOCK, HOLDLOCK)
            INNER JOIN dbo.Branches b WITH (UPDLOCK, HOLDLOCK)
                ON b.BranchId = u.BranchId
               AND b.OrganizationId = u.OrganizationId
            INNER JOIN dbo.Counters c WITH (UPDLOCK, HOLDLOCK)
                ON c.AssignedStaffId = u.UserId
               AND c.BranchId = b.BranchId
            INNER JOIN dbo.Services s WITH (UPDLOCK, HOLDLOCK)
                ON s.ServiceId = c.ServiceId
               AND s.OrganizationId = u.OrganizationId
            INNER JOIN dbo.Organizations o
                ON o.OrganizationId = u.OrganizationId
            INNER JOIN dbo.EmployeeServices es WITH (UPDLOCK, HOLDLOCK)
                ON es.EmployeeUserId = u.UserId
               AND es.ServiceId = s.ServiceId
               AND es.OrganizationId = u.OrganizationId
               AND es.BranchId = b.BranchId
            WHERE u.UserId = @EmployeeId
              AND u.Role = 'EMPLOYEE'
              AND u.IsActive = 1
              AND b.IsActive = 1
              AND c.IsActive = 1
              AND s.IsActive = 1;
            """;

            int branchId = 0;

            int counterId;
            string counterName;
            int counterNumber;
            int serviceId;
            string serviceName;
            string timeZoneId;
            bool assignmentFound = false;

            await using (var command = new SqlCommand(
                assignmentSql,
                connection,
                (SqlTransaction)transaction))
            {
                command.Parameters.Add(
                    "@EmployeeId",
                    SqlDbType.Int).Value = employeeId;

                await using (var reader =
                    await command.ExecuteReaderAsync(cancellationToken))
                {
                    if (await reader.ReadAsync(cancellationToken))
                    {
                        assignmentFound = true;

                        timeZoneId = reader.GetString(
                            reader.GetOrdinal("TimeZoneId"));

                        branchId = reader.GetInt32(
                            reader.GetOrdinal("BranchId"));

                        counterId = reader.GetInt32(
                            reader.GetOrdinal("CounterId"));

                        counterName = reader.GetString(
                            reader.GetOrdinal("CounterName"));

                        counterNumber = reader.GetInt32(
                            reader.GetOrdinal("CounterNumber"));

                        serviceId = reader.GetInt32(
                            reader.GetOrdinal("ServiceId"));

                        serviceName = reader.GetString(
                            reader.GetOrdinal("ServiceName"));
                    }
                    else
                    {
                        timeZoneId = string.Empty;
                        branchId = 0;
                        counterName = string.Empty;
                        serviceName = string.Empty;
                        counterId = 0;
                        counterNumber = 0;
                        serviceId = 0;
                    }
                }
            }

            if (!assignmentFound)
            {
                await transaction.RollbackAsync(CancellationToken.None);

                return Conflict(new
                {
                    message = "You cannot resume the queue. Ensure your account, branch, counter, and service are active and correctly assigned."
                });
            }

            // 2. Calculate today's date using the organization's timezone.
            TimeZoneInfo timeZone;

            try
            {
                timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
            }
            catch (TimeZoneNotFoundException)
            {
                await transaction.RollbackAsync(CancellationToken.None);

                return StatusCode(500, new
                {
                    message = "The organization's configured timezone could not be found."
                });
            }
            catch (InvalidTimeZoneException)
            {
                await transaction.RollbackAsync(CancellationToken.None);

                return StatusCode(500, new
                {
                    message = "The organization's configured timezone is invalid."
                });
            }

            DateTime queueDate = TimeZoneInfo
                .ConvertTimeFromUtc(DateTime.UtcNow, timeZone)
                .Date;

            // 3. Lock and retrieve today's queue.
            const string queueSql = """
            SELECT QueueId, QueueStatus
            FROM dbo.Queues WITH (UPDLOCK, HOLDLOCK)
            WHERE CounterId = @CounterId
              AND QueueDate = @QueueDate;
            """;

            int? queueId = null;
            string? queueStatus = null;

            await using (var command = new SqlCommand(
                queueSql,
                connection,
                (SqlTransaction)transaction))
            {
                command.Parameters.Add(
                    "@CounterId",
                    SqlDbType.Int).Value = counterId;

                command.Parameters.Add(
                    "@QueueDate",
                    SqlDbType.Date).Value = queueDate;

                await using (var reader =
                    await command.ExecuteReaderAsync(cancellationToken))
                {
                    if (await reader.ReadAsync(cancellationToken))
                    {
                        queueId = reader.GetInt32(
                            reader.GetOrdinal("QueueId"));

                        queueStatus = reader.GetString(
                            reader.GetOrdinal("QueueStatus"));
                    }
                }
            }

            if (!queueId.HasValue)
            {
                await transaction.RollbackAsync(CancellationToken.None);

                return NotFound(new
                {
                    message = "There is no queue for your counter today."
                });
            }

            // 4. Only PAUSED queues can be resumed.
            if (queueStatus != "PAUSED")
            {
                await transaction.RollbackAsync(CancellationToken.None);

                return Conflict(new
                {
                    message = $"The queue cannot be resumed because its current status is {queueStatus}."
                });
            }

            // 5. Resume the queue.
            const string updateSql = """
            UPDATE dbo.Queues
            SET QueueStatus = 'OPEN'
            WHERE QueueId = @QueueId
              AND QueueStatus = 'PAUSED';
            """;

            await using (var command = new SqlCommand(
                updateSql,
                connection,
                (SqlTransaction)transaction))
            {
                command.Parameters.Add(
                    "@QueueId",
                    SqlDbType.Int).Value = queueId.Value;

                await command.ExecuteNonQueryAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);

            await TryBroadcastBranchDisplayAsync(branchId);

            return Ok(new
            {
                message = "Queue resumed successfully.",
                queueId = queueId.Value,
                counterId,
                counterName,
                counterNumber,
                serviceId,
                serviceName,
                queueDate,
                queueStatus = "OPEN"
            });
        }
        catch
        {
            if (transaction.Connection != null)
            {
                await transaction.RollbackAsync(CancellationToken.None);
            }

            throw;
        }
    }


    [HttpPatch("end")]
    public async Task<IActionResult> EndQueue(
        CancellationToken cancellationToken)
    {
        if (!int.TryParse(
            User.FindFirstValue("sub"),
            out int employeeId))
        {
            return Unauthorized(new
            {
                message = "Invalid employee identity."
            });
        }

        await using var connection =
            _dbConnectionFactory.CreateConnection();

        await connection.OpenAsync(cancellationToken);

        await using var transaction =
            await connection.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        try
        {
            // 1. Resolve the employee's assigned counter.
            // Unlike resume, ending is allowed even if the branch,
            // counter, or service has been deactivated.
            const string assignmentSql = """
            SELECT
                o.TimeZoneId,
                b.BranchId,
            c.CounterId,
                c.CounterName,
                c.CounterNumber,
                s.ServiceId,
                s.ServiceName
            FROM dbo.Users u WITH (UPDLOCK, HOLDLOCK)
            INNER JOIN dbo.Branches b WITH (UPDLOCK, HOLDLOCK)
                ON b.BranchId = u.BranchId
               AND b.OrganizationId = u.OrganizationId
            INNER JOIN dbo.Counters c WITH (UPDLOCK, HOLDLOCK)
                ON c.AssignedStaffId = u.UserId
               AND c.BranchId = b.BranchId
            INNER JOIN dbo.Services s WITH (UPDLOCK, HOLDLOCK)
                ON s.ServiceId = c.ServiceId
               AND s.OrganizationId = u.OrganizationId
            INNER JOIN dbo.Organizations o
                ON o.OrganizationId = u.OrganizationId
            INNER JOIN dbo.EmployeeServices es WITH (UPDLOCK, HOLDLOCK)
                ON es.EmployeeUserId = u.UserId
               AND es.ServiceId = s.ServiceId
               AND es.OrganizationId = u.OrganizationId
               AND es.BranchId = b.BranchId
            WHERE u.UserId = @EmployeeId
              AND u.Role = 'EMPLOYEE'
              AND u.IsActive = 1;
            """;

            int branchId = 0;

            int counterId;
            string counterName;
            int counterNumber;
            int serviceId;
            string serviceName;
            string timeZoneId;
            bool assignmentFound = false;

            await using (var command = new SqlCommand(
                assignmentSql,
                connection,
                (SqlTransaction)transaction))
            {
                command.Parameters.Add(
                    "@EmployeeId",
                    SqlDbType.Int).Value = employeeId;

                await using (var reader =
                    await command.ExecuteReaderAsync(cancellationToken))
                {
                    if (await reader.ReadAsync(cancellationToken))
                    {
                        assignmentFound = true;

                        timeZoneId = reader.GetString(
                            reader.GetOrdinal("TimeZoneId"));

                        branchId = reader.GetInt32(
                            reader.GetOrdinal("BranchId"));

                        counterId = reader.GetInt32(
                            reader.GetOrdinal("CounterId"));

                        counterName = reader.GetString(
                            reader.GetOrdinal("CounterName"));

                        counterNumber = reader.GetInt32(
                            reader.GetOrdinal("CounterNumber"));

                        serviceId = reader.GetInt32(
                            reader.GetOrdinal("ServiceId"));

                        serviceName = reader.GetString(
                            reader.GetOrdinal("ServiceName"));
                    }
                    else
                    {
                        timeZoneId = string.Empty;
                        branchId = 0;
                        counterName = string.Empty;
                        serviceName = string.Empty;
                        counterId = 0;
                        counterNumber = 0;
                        serviceId = 0;
                    }
                }
            }

            if (!assignmentFound)
            {
                await transaction.RollbackAsync(CancellationToken.None);

                return Conflict(new
                {
                    message = "You do not have an assigned counter or service."
                });
            }

            // 2. Calculate today's date in the organization's timezone.
            TimeZoneInfo timeZone;

            try
            {
                timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
            }
            catch (TimeZoneNotFoundException)
            {
                await transaction.RollbackAsync(CancellationToken.None);

                return StatusCode(500, new
                {
                    message = "The organization's configured timezone could not be found."
                });
            }
            catch (InvalidTimeZoneException)
            {
                await transaction.RollbackAsync(CancellationToken.None);

                return StatusCode(500, new
                {
                    message = "The organization's configured timezone is invalid."
                });
            }

            DateTime queueDate = TimeZoneInfo
                .ConvertTimeFromUtc(DateTime.UtcNow, timeZone)
                .Date;

            // 3. Lock and retrieve today's queue.
            const string queueSql = """
            SELECT QueueId, QueueStatus
            FROM dbo.Queues WITH (UPDLOCK, HOLDLOCK)
            WHERE CounterId = @CounterId
              AND QueueDate = @QueueDate;
            """;

            int? queueId = null;
            string? queueStatus = null;

            await using (var command = new SqlCommand(
                queueSql,
                connection,
                (SqlTransaction)transaction))
            {
                command.Parameters.Add(
                    "@CounterId",
                    SqlDbType.Int).Value = counterId;

                command.Parameters.Add(
                    "@QueueDate",
                    SqlDbType.Date).Value = queueDate;

                await using (var reader =
                    await command.ExecuteReaderAsync(cancellationToken))
                {
                    if (await reader.ReadAsync(cancellationToken))
                    {
                        queueId = reader.GetInt32(
                            reader.GetOrdinal("QueueId"));

                        queueStatus = reader.GetString(
                            reader.GetOrdinal("QueueStatus"));
                    }
                }
            }

            if (!queueId.HasValue)
            {
                await transaction.RollbackAsync(CancellationToken.None);

                return NotFound(new
                {
                    message = "There is no queue for your counter today."
                });
            }

            if (queueStatus != "OPEN" && queueStatus != "PAUSED")
            {
                await transaction.RollbackAsync(CancellationToken.None);

                return Conflict(new
                {
                    message = $"The queue cannot be ended because its current status is {queueStatus}."
                });
            }

            // 4. Check whether unfinished tickets remain.
            const string unfinishedTicketsSql = """
            SELECT COUNT(1)
            FROM dbo.Tickets WITH (UPDLOCK, HOLDLOCK)
            WHERE QueueId = @QueueId
              AND Status IN ('WAITING', 'CALLED');
            """;

            int unfinishedTickets;

            await using (var command = new SqlCommand(
                unfinishedTicketsSql,
                connection,
                (SqlTransaction)transaction))
            {
                command.Parameters.Add(
                    "@QueueId",
                    SqlDbType.Int).Value = queueId.Value;

                unfinishedTickets = Convert.ToInt32(
                    await command.ExecuteScalarAsync(cancellationToken));
            }

            if (unfinishedTickets > 0)
            {
                await transaction.RollbackAsync(CancellationToken.None);

                return Conflict(new
                {
                    message = "The queue cannot be ended while waiting or currently called tickets remain. Complete, skip, or cancel those tickets first.",
                    unfinishedTickets
                });
            }

            // 5. Close the queue.
            const string updateSql = """
            UPDATE dbo.Queues
            SET QueueStatus = 'CLOSED'
            WHERE QueueId = @QueueId
              AND QueueStatus IN ('OPEN', 'PAUSED');
            """;

            await using (var command = new SqlCommand(
                updateSql,
                connection,
                (SqlTransaction)transaction))
            {
                command.Parameters.Add(
                    "@QueueId",
                    SqlDbType.Int).Value = queueId.Value;

                await command.ExecuteNonQueryAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);

            await TryBroadcastBranchDisplayAsync(branchId);

            return Ok(new
            {
                message = "Queue ended successfully.",
                queueId = queueId.Value,
                counterId,
                counterName,
                counterNumber,
                serviceId,
                serviceName,
                queueDate,
                queueStatus = "CLOSED"
            });
        }
        catch
        {
            if (transaction.Connection != null)
            {
                await transaction.RollbackAsync(CancellationToken.None);
            }

            throw;
        }
    }


    // POST: api/employee/queue/next
    [HttpPost("next")]
    public async Task<IActionResult> CallNextCustomer(
        CancellationToken cancellationToken)
    {
        if (!int.TryParse(
            User.FindFirstValue("sub"),
            out int employeeId))
        {
            return Unauthorized(new
            {
                message = "Invalid employee identity."
            });
        }

        await using var connection =
            _dbConnectionFactory.CreateConnection();

        await connection.OpenAsync(cancellationToken);

        await using var transaction =
            await connection.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        try
        {
            // 1. Resolve the employee's active counter and service.
            const string assignmentSql = """
        SELECT
            o.TimeZoneId,
            b.BranchId,
            c.CounterId,
            c.CounterName,
            c.CounterNumber,
            s.ServiceId,
            s.ServiceName
        FROM dbo.Users u WITH (UPDLOCK, HOLDLOCK)
        INNER JOIN dbo.Branches b WITH (UPDLOCK, HOLDLOCK)
            ON b.BranchId = u.BranchId
           AND b.OrganizationId = u.OrganizationId
        INNER JOIN dbo.Counters c WITH (UPDLOCK, HOLDLOCK)
            ON c.AssignedStaffId = u.UserId
           AND c.BranchId = b.BranchId
        INNER JOIN dbo.Services s WITH (UPDLOCK, HOLDLOCK)
            ON s.ServiceId = c.ServiceId
           AND s.OrganizationId = u.OrganizationId
        INNER JOIN dbo.Organizations o
            ON o.OrganizationId = u.OrganizationId
        INNER JOIN dbo.EmployeeServices es WITH (UPDLOCK, HOLDLOCK)
            ON es.EmployeeUserId = u.UserId
           AND es.ServiceId = s.ServiceId
           AND es.OrganizationId = u.OrganizationId
           AND es.BranchId = b.BranchId
        WHERE u.UserId = @EmployeeId
          AND u.Role = 'EMPLOYEE'
          AND u.IsActive = 1
          AND b.IsActive = 1
          AND c.IsActive = 1
          AND s.IsActive = 1;
        """;

            int branchId = 0;

            int counterId = 0;
            string counterName = string.Empty;
            int counterNumber = 0;
            int serviceId = 0;
            string serviceName = string.Empty;
            string timeZoneId = string.Empty;
            bool assignmentFound = false;

            await using (var command = new SqlCommand(
                assignmentSql,
                connection,
                (SqlTransaction)transaction))
            {
                command.Parameters.Add(
                    "@EmployeeId",
                    SqlDbType.Int).Value = employeeId;

                await using (var reader =
                    await command.ExecuteReaderAsync(cancellationToken))
                {
                    if (await reader.ReadAsync(cancellationToken))
                    {
                        assignmentFound = true;

                        timeZoneId = reader.GetString(
                            reader.GetOrdinal("TimeZoneId"));

                        branchId = reader.GetInt32(
                            reader.GetOrdinal("BranchId"));

                        counterId = reader.GetInt32(
                            reader.GetOrdinal("CounterId"));

                        counterName = reader.GetString(
                            reader.GetOrdinal("CounterName"));

                        counterNumber = reader.GetInt32(
                            reader.GetOrdinal("CounterNumber"));

                        serviceId = reader.GetInt32(
                            reader.GetOrdinal("ServiceId"));

                        serviceName = reader.GetString(
                            reader.GetOrdinal("ServiceName"));
                    }
                }
            }

            if (!assignmentFound)
            {
                await transaction.RollbackAsync(CancellationToken.None);

                return Conflict(new
                {
                    message = "You do not have an active counter and service assignment."
                });
            }

            // 2. Calculate today's date using the organization's timezone.
            TimeZoneInfo timeZone;

            try
            {
                timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
            }
            catch (TimeZoneNotFoundException)
            {
                await transaction.RollbackAsync(CancellationToken.None);

                return StatusCode(500, new
                {
                    message = "The organization's configured timezone could not be found."
                });
            }
            catch (InvalidTimeZoneException)
            {
                await transaction.RollbackAsync(CancellationToken.None);

                return StatusCode(500, new
                {
                    message = "The organization's configured timezone is invalid."
                });
            }

            DateTime queueDate = TimeZoneInfo
                .ConvertTimeFromUtc(DateTime.UtcNow, timeZone)
                .Date;

            // 3. Lock today's queue. This serializes Next operations
            // for this queue so two requests cannot call the same ticket.
            const string queueSql = """
        SELECT QueueId, QueueStatus
        FROM dbo.Queues WITH (UPDLOCK, HOLDLOCK)
        WHERE CounterId = @CounterId
          AND QueueDate = @QueueDate;
        """;

            int? queueId = null;
            string? queueStatus = null;

            await using (var command = new SqlCommand(
                queueSql,
                connection,
                (SqlTransaction)transaction))
            {
                command.Parameters.Add(
                    "@CounterId",
                    SqlDbType.Int).Value = counterId;

                command.Parameters.Add(
                    "@QueueDate",
                    SqlDbType.Date).Value = queueDate;

                await using (var reader =
                    await command.ExecuteReaderAsync(cancellationToken))
                {
                    if (await reader.ReadAsync(cancellationToken))
                    {
                        queueId = reader.GetInt32(
                            reader.GetOrdinal("QueueId"));

                        queueStatus = reader.GetString(
                            reader.GetOrdinal("QueueStatus"));
                    }
                }
            }

            if (!queueId.HasValue)
            {
                await transaction.RollbackAsync(CancellationToken.None);

                return NotFound(new
                {
                    message = "There is no queue for your counter today. Start the queue first."
                });
            }

            if (queueStatus != "OPEN")
            {
                await transaction.RollbackAsync(CancellationToken.None);

                return Conflict(new
                {
                    message = $"You cannot call the next customer because the queue is {queueStatus}."
                });
            }

            // 4. Find the ticket currently being handled.
            // In this workflow, CALLED means the customer is currently
            // being served. There must never be more than one.
            const string currentTicketSql = """
        SELECT TOP (2)
            TicketId,
            TicketNumber,
            QueuePosition,
            CustomerId
        FROM dbo.Tickets WITH (UPDLOCK, HOLDLOCK)
        WHERE QueueId = @QueueId
          AND Status = 'CALLED'
        ORDER BY CalledAt, TicketId;
        """;

            int? currentTicketId = null;
            string? currentTicketNumber = null;
            int? currentQueuePosition = null;
            int? currentCustomerId = null;
            bool multipleCurrentTickets = false;

            await using (var command = new SqlCommand(
                currentTicketSql,
                connection,
                (SqlTransaction)transaction))
            {
                command.Parameters.Add(
                    "@QueueId",
                    SqlDbType.Int).Value = queueId.Value;

                await using (var reader =
                    await command.ExecuteReaderAsync(cancellationToken))
                {
                    if (await reader.ReadAsync(cancellationToken))
                    {
                        currentTicketId = reader.GetInt32(
                            reader.GetOrdinal("TicketId"));

                        currentTicketNumber = reader.GetString(
                            reader.GetOrdinal("TicketNumber"));

                        currentQueuePosition = reader.GetInt32(
                            reader.GetOrdinal("QueuePosition"));

                        currentCustomerId = reader.GetInt32(
                            reader.GetOrdinal("CustomerId"));

                        if (await reader.ReadAsync(cancellationToken))
                        {
                            multipleCurrentTickets = true;
                        }
                    }
                }
            }

            if (multipleCurrentTickets)
            {
                await transaction.RollbackAsync(CancellationToken.None);

                return Conflict(new
                {
                    message = "The queue has multiple CALLED tickets. Resolve this data inconsistency before continuing."
                });
            }

            // 5. Complete the previous customer, if one exists.
            object? completedTicket = null;

            if (currentTicketId.HasValue)
            {
                const string completeTicketSql = """
            UPDATE dbo.Tickets
            SET
                Status = 'SERVED',
                CompletedAt = SYSUTCDATETIME()
            WHERE TicketId = @TicketId
              AND QueueId = @QueueId
              AND Status = 'CALLED';
            """;

                int affectedRows;

                await using (var command = new SqlCommand(
                    completeTicketSql,
                    connection,
                    (SqlTransaction)transaction))
                {
                    command.Parameters.Add(
                        "@TicketId",
                        SqlDbType.Int).Value = currentTicketId.Value;

                    command.Parameters.Add(
                        "@QueueId",
                        SqlDbType.Int).Value = queueId.Value;

                    affectedRows =
                        await command.ExecuteNonQueryAsync(cancellationToken);
                }

                if (affectedRows != 1)
                {
                    await transaction.RollbackAsync(CancellationToken.None);

                    return Conflict(new
                    {
                        message = "The current ticket changed before it could be completed. Refresh and try again."
                    });
                }

                completedTicket = new
                {
                    ticketId = currentTicketId.Value,
                    ticketNumber = currentTicketNumber!,
                    queuePosition = currentQueuePosition!.Value,
                    customerId = currentCustomerId!.Value,
                    status = "SERVED"
                };
            }

            // 6. Select the next waiting ticket in FIFO order.
            const string nextTicketSql = """
        SELECT TOP (1)
            t.TicketId,
            t.TicketNumber,
            t.QueuePosition,
            t.CustomerId,
            u.FullName AS CustomerName,
            u.PhoneNumber AS CustomerPhone
        FROM dbo.Tickets t WITH (UPDLOCK, HOLDLOCK)
        INNER JOIN dbo.Users u
            ON u.UserId = t.CustomerId
        WHERE t.QueueId = @QueueId
          AND t.Status = 'WAITING'
        ORDER BY t.QueuePosition ASC, t.CreatedAt ASC, t.TicketId ASC;
        """;

            int? nextTicketId = null;
            string? nextTicketNumber = null;
            int? nextQueuePosition = null;
            int? nextCustomerId = null;
            string? nextCustomerName = null;
            string? nextCustomerPhone = null;

            await using (var command = new SqlCommand(
                nextTicketSql,
                connection,
                (SqlTransaction)transaction))
            {
                command.Parameters.Add(
                    "@QueueId",
                    SqlDbType.Int).Value = queueId.Value;

                await using (var reader =
                    await command.ExecuteReaderAsync(cancellationToken))
                {
                    if (await reader.ReadAsync(cancellationToken))
                    {
                        nextTicketId = reader.GetInt32(
                            reader.GetOrdinal("TicketId"));

                        nextTicketNumber = reader.GetString(
                            reader.GetOrdinal("TicketNumber"));

                        nextQueuePosition = reader.GetInt32(
                            reader.GetOrdinal("QueuePosition"));

                        nextCustomerId = reader.GetInt32(
                            reader.GetOrdinal("CustomerId"));

                        nextCustomerName = reader.GetString(
    reader.GetOrdinal("CustomerName"));

                        nextCustomerPhone = reader.IsDBNull(
                            reader.GetOrdinal("CustomerPhone"))
                                ? null
                                : reader.GetString(reader.GetOrdinal("CustomerPhone"));
                    }
                }
            }

            // 7. Mark the next customer as CALLED.
            object? calledTicket = null;

            if (nextTicketId.HasValue)
            {
                const string callTicketSql = """
            UPDATE dbo.Tickets
            SET
                Status = 'CALLED',
                CalledAt = SYSUTCDATETIME(),
                ServedByUserId = @EmployeeId
            WHERE TicketId = @TicketId
              AND QueueId = @QueueId
              AND Status = 'WAITING';
            """;

                int affectedRows;

                await using (var command = new SqlCommand(
                    callTicketSql,
                    connection,
                    (SqlTransaction)transaction))
                {
                    command.Parameters.Add(
                        "@EmployeeId",
                        SqlDbType.Int).Value = employeeId;

                    command.Parameters.Add(
                        "@TicketId",
                        SqlDbType.Int).Value = nextTicketId.Value;

                    command.Parameters.Add(
                        "@QueueId",
                        SqlDbType.Int).Value = queueId.Value;

                    affectedRows =
                        await command.ExecuteNonQueryAsync(cancellationToken);
                }

                if (affectedRows != 1)
                {
                    await transaction.RollbackAsync(CancellationToken.None);

                    return Conflict(new
                    {
                        message = "The next ticket changed before it could be called. Refresh and try again."
                    });
                }

                calledTicket = new
                {
                    ticketId = nextTicketId.Value,
                    ticketNumber = nextTicketNumber!,
                    queuePosition = nextQueuePosition!.Value,
                    customerId = nextCustomerId!.Value,
                    status = "CALLED",
                    customerName = nextCustomerName,
                    customerPhone = nextCustomerPhone,
                };
            }

            // 8. Commit both ticket changes together.
            await transaction.CommitAsync(cancellationToken);

            // 9. Update the public branch display.
            try
            {
                await TryBroadcastBranchDisplayAsync(branchId);
            }
            catch (Exception notificationException)
            {
                _logger.LogError(
                    notificationException,
                    "Queue display notification failed after Next operation for queue {QueueId}.",
                    queueId.Value);
            }

            // 10. Notify the previous customer that their ticket was served.
            if (currentTicketId is int completedTicketId &&
    currentCustomerId is int completedCustomerId &&
    currentQueuePosition is int completedQueuePosition &&
    currentTicketNumber is not null)
            {
                try
                {
                    await _customerNotificationBroadcaster.SendTicketUpdatedAsync(
    completedCustomerId,
    completedTicketId,
    currentTicketNumber,
    "SERVED",
    completedQueuePosition,
    queueId.Value,
    CancellationToken.None);
                }
                catch (Exception notificationException)
                {
                    _logger.LogError(
                        notificationException,
                        "Could not notify customer {CustomerId} that ticket {TicketId} was served.",
                        currentCustomerId.Value,
                        currentTicketId.Value);
                }
            }

            // 11. Notify the next customer that their ticket was called.
            if (nextTicketId.HasValue)
            {
                try
                {
                    await _customerNotificationBroadcaster.SendTicketUpdatedAsync(
                        nextCustomerId!.Value,
                        nextTicketId.Value,
                        nextTicketNumber!,
                        "CALLED",
                        nextQueuePosition!.Value,
                        queueId.Value,
                        CancellationToken.None);
                }
                catch (Exception notificationException)
                {
                    _logger.LogError(
                        notificationException,
                        "Could not notify customer {CustomerId} that ticket {TicketId} was called.",
                        nextCustomerId.Value,
                        nextTicketId.Value);
                }
            }

            return Ok(new
            {
                message = calledTicket == null
                    ? completedTicket == null
                        ? "There are no waiting customers."
                        : "The previous customer was completed. There are no more waiting customers."
                    : "Next customer called successfully.",

                queueId = queueId.Value,
                counterId,
                counterName,
                counterNumber,
                serviceId,
                serviceName,
                completedTicket,
                calledTicket,
                hasNextCustomer = calledTicket != null
            });
        }
        catch
        {
            try
            {
                if (transaction.Connection != null)
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                }
            }
            catch
            {
                // Preserve the original exception.
            }

            throw;
        }
    }





    // A display update is secondary to the database operation. The database
    // transaction has already committed, so a SignalR failure must not make
    // the API report that the queue operation itself failed.
    private async Task TryBroadcastBranchDisplayAsync(int branchId)
    {
        try
        {
            await _queueDisplayBroadcaster.BroadcastBranchDisplayAsync(
                branchId,
                CancellationToken.None);
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Could not broadcast the display-board update for branch {BranchId}.",
                branchId);
        }
    }

}
