using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using QLess.Api.Data;
using QLess.Api.DTOs.Admin.Queues;
using System;
using System.Collections.Generic;
using System.Data;
using System.Threading;
using System.Threading.Tasks;

namespace QLess.Api.Controllers;

[ApiController]
[Authorize(Roles = "ADMIN")]
[Route("api/admin/queues")]
public class AdminQueuesController : ControllerBase
{
    private readonly DbConnectionFactory _dbConnectionFactory;
    private readonly ILogger<AdminQueuesController> _logger;

    public AdminQueuesController(
        DbConnectionFactory dbConnectionFactory,
        ILogger<AdminQueuesController> logger)
    {
        _dbConnectionFactory = dbConnectionFactory;
        _logger = logger;
    }

    // GET: api/admin/queues
    // GET: api/admin/queues?branchId=5
    [HttpGet]
    public async Task<IActionResult> GetQueues(
        [FromQuery] int? branchId,
        CancellationToken cancellationToken)
    {
        if (!TryGetOrganizationId(out int organizationId))
            return Forbid();

        if (branchId.HasValue && branchId.Value <= 0)
        {
            return BadRequest(new
            {
                message = "Branch ID must be a positive number."
            });
        }

        try
        {
            await using var connection =
                _dbConnectionFactory.CreateConnection();

            await connection.OpenAsync(cancellationToken);

            // 1. Retrieve the organization's timezone and validate
            //    that the requested branch belongs to this organization.
            const string organizationSql = """
                SELECT
                    o.TimeZoneId,
                    CAST(
                        CASE
                            WHEN @BranchId IS NULL THEN 1
                            WHEN EXISTS
                            (
                                SELECT 1
                                FROM dbo.Branches b
                                WHERE b.BranchId = @BranchId
                                  AND b.OrganizationId = o.OrganizationId
                            )
                            THEN 1
                            ELSE 0
                        END
                    AS BIT) AS IsValidBranch
                FROM dbo.Organizations o
                WHERE o.OrganizationId = @OrganizationId;
                """;

            string timeZoneId;
            bool isValidBranch;

            await using (var command = new SqlCommand(
                organizationSql,
                connection))
            {
                command.Parameters.Add(
                    "@OrganizationId",
                    SqlDbType.Int).Value = organizationId;

                command.Parameters.Add(
                    "@BranchId",
                    SqlDbType.Int).Value =
                    (object?)branchId ?? DBNull.Value;

                await using var reader =
                    await command.ExecuteReaderAsync(cancellationToken);

                if (!await reader.ReadAsync(cancellationToken))
                {
                    return NotFound(new
                    {
                        message = "Organization not found."
                    });
                }

                timeZoneId = reader.GetString(
                    reader.GetOrdinal("TimeZoneId"));

                isValidBranch = reader.GetBoolean(
                    reader.GetOrdinal("IsValidBranch"));
            }

            if (!isValidBranch)
            {
                return NotFound(new
                {
                    message = "Branch not found in your organization."
                });
            }

            // 2. Calculate the current business date using the
            //    organization's configured timezone.
            TimeZoneInfo timeZone;

            try
            {
                timeZone = TimeZoneInfo.FindSystemTimeZoneById(
                    timeZoneId);
            }
            catch (TimeZoneNotFoundException)
            {
                _logger.LogError(
                    "Unknown timezone {TimeZoneId} for organization {OrganizationId}.",
                    timeZoneId,
                    organizationId);

                return StatusCode(500, new
                {
                    message = "The organization's timezone is not configured correctly."
                });
            }
            catch (InvalidTimeZoneException)
            {
                _logger.LogError(
                    "Invalid timezone {TimeZoneId} for organization {OrganizationId}.",
                    timeZoneId,
                    organizationId);

                return StatusCode(500, new
                {
                    message = "The organization's timezone is not configured correctly."
                });
            }

            DateTime queueDate = TimeZoneInfo
                .ConvertTimeFromUtc(DateTime.UtcNow, timeZone)
                .Date;

            // 3. Retrieve today's queues and aggregate ticket statuses.
            const string queuesSql = """
                SELECT
                    q.QueueId,
                    q.QueueDate,
                    q.QueueStatus,
                    q.CreatedAt,

                    c.CounterId,
                    c.CounterName,
                    c.CounterNumber,

                    b.BranchId,
                    b.BranchName,

                    s.ServiceId,
                    s.ServiceName,

                    u.UserId AS EmployeeId,
                    u.FullName AS EmployeeName,

                    COUNT(t.TicketId) AS TotalTickets,

                    SUM(
                        CASE
                            WHEN t.Status = 'WAITING' THEN 1
                            ELSE 0
                        END
                    ) AS WaitingCount,

                    SUM(
                        CASE
                            WHEN t.Status = 'CALLED' THEN 1
                            ELSE 0
                        END
                    ) AS CalledCount,

                    SUM(
                        CASE
                            WHEN t.Status = 'SERVED' THEN 1
                            ELSE 0
                        END
                    ) AS CompletedCount,

                    SUM(
                        CASE
                            WHEN t.Status = 'CANCELLED' THEN 1
                            ELSE 0
                        END
                    ) AS CancelledCount,

                    SUM(
                        CASE
                            WHEN t.Status = 'SKIPPED' THEN 1
                            ELSE 0
                        END
                    ) AS SkippedCount

                FROM dbo.Queues q

                INNER JOIN dbo.Counters c
                    ON c.CounterId = q.CounterId
                   AND c.ServiceId = q.ServiceId

                INNER JOIN dbo.Branches b
                    ON b.BranchId = c.BranchId

                INNER JOIN dbo.Services s
                    ON s.ServiceId = q.ServiceId
                   AND s.OrganizationId = b.OrganizationId

                LEFT JOIN dbo.Users u
                    ON u.UserId = c.AssignedStaffId
                   AND u.Role = 'EMPLOYEE'

                LEFT JOIN dbo.Tickets t
                    ON t.QueueId = q.QueueId
                   AND t.ServiceId = q.ServiceId

                WHERE b.OrganizationId = @OrganizationId
                  AND q.QueueDate = @QueueDate
                  AND
                  (
                      @BranchId IS NULL
                      OR b.BranchId = @BranchId
                  )

                GROUP BY
                    q.QueueId,
                    q.QueueDate,
                    q.QueueStatus,
                    q.CreatedAt,

                    c.CounterId,
                    c.CounterName,
                    c.CounterNumber,

                    b.BranchId,
                    b.BranchName,

                    s.ServiceId,
                    s.ServiceName,

                    u.UserId,
                    u.FullName

                ORDER BY
                    b.BranchName,
                    c.CounterNumber,
                    c.CounterName;
                """;

            var queues = new List<AdminQueueMonitoringResponse>();

            await using (var command = new SqlCommand(
                queuesSql,
                connection))
            {
                command.Parameters.Add(
                    "@OrganizationId",
                    SqlDbType.Int).Value = organizationId;

                command.Parameters.Add(
                    "@QueueDate",
                    SqlDbType.Date).Value = queueDate;

                command.Parameters.Add(
                    "@BranchId",
                    SqlDbType.Int).Value =
                    (object?)branchId ?? DBNull.Value;

                await using var reader =
                    await command.ExecuteReaderAsync(cancellationToken);

                while (await reader.ReadAsync(cancellationToken))
                {
                    queues.Add(ReadQueue(reader));
                }
            }

            return Ok(new
            {
                queueDate,
                branchId,
                totalQueues = queues.Count,
                queues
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
                "Error retrieving queue monitoring data for organization {OrganizationId}.",
                organizationId);

            return StatusCode(500, new
            {
                message = "An unexpected error occurred while retrieving queue monitoring data."
            });
        }
    }

    private bool TryGetOrganizationId(out int organizationId)
    {
        var claim = User.FindFirst("organizationId")?.Value;

        return int.TryParse(claim, out organizationId)
            && organizationId > 0;
    }

    private static AdminQueueMonitoringResponse ReadQueue(
        SqlDataReader reader)
    {
        return new AdminQueueMonitoringResponse
        {
            QueueId = reader.GetInt32(
                reader.GetOrdinal("QueueId")),

            QueueDate = reader.GetDateTime(
                reader.GetOrdinal("QueueDate")),

            QueueStatus = reader.GetString(
                reader.GetOrdinal("QueueStatus")),

            CreatedAt = reader.GetDateTime(
                reader.GetOrdinal("CreatedAt")),

            CounterId = reader.GetInt32(
                reader.GetOrdinal("CounterId")),

            CounterName = reader.GetString(
                reader.GetOrdinal("CounterName")),

            CounterNumber = reader.GetInt32(
                reader.GetOrdinal("CounterNumber")),

            BranchId = reader.GetInt32(
                reader.GetOrdinal("BranchId")),

            BranchName = reader.GetString(
                reader.GetOrdinal("BranchName")),

            ServiceId = reader.GetInt32(
                reader.GetOrdinal("ServiceId")),

            ServiceName = reader.GetString(
                reader.GetOrdinal("ServiceName")),

            EmployeeId = reader.IsDBNull(
                reader.GetOrdinal("EmployeeId"))
                    ? null
                    : reader.GetInt32(
                        reader.GetOrdinal("EmployeeId")),

            EmployeeName = reader.IsDBNull(
                reader.GetOrdinal("EmployeeName"))
                    ? null
                    : reader.GetString(
                        reader.GetOrdinal("EmployeeName")),

            TotalTickets = reader.GetInt32(
                reader.GetOrdinal("TotalTickets")),

            WaitingCount = reader.GetInt32(
                reader.GetOrdinal("WaitingCount")),

            CalledCount = reader.GetInt32(
                reader.GetOrdinal("CalledCount")),

            CompletedCount = reader.GetInt32(
                reader.GetOrdinal("CompletedCount")),

            CancelledCount = reader.GetInt32(
                reader.GetOrdinal("CancelledCount")),

            SkippedCount = reader.GetInt32(
                reader.GetOrdinal("SkippedCount"))
        };
    }
}