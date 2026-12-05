
using Microsoft.AspNetCore.SignalR;
using QLess.Api.Hubs;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace QLess.Api.Services;

public class CustomerNotificationBroadcaster
{
    private readonly IHubContext<QueueHub> _hubContext;
    private readonly ILogger<CustomerNotificationBroadcaster> _logger;

    public CustomerNotificationBroadcaster(
        IHubContext<QueueHub> hubContext,
        ILogger<CustomerNotificationBroadcaster> logger)
    {
        _hubContext = hubContext;
        _logger = logger;
    }

    public async Task SendTicketUpdatedAsync(
        int customerId,
        int ticketId,
        string ticketNumber,
        string status,
        int queuePosition,
        int queueId,
        CancellationToken cancellationToken = default)
    {
        if (customerId <= 0)
            throw new ArgumentOutOfRangeException(nameof(customerId));

        if (ticketId <= 0)
            throw new ArgumentOutOfRangeException(nameof(ticketId));

        var notification = new
        {
            ticketId,
            ticketNumber,
            status,
            queuePosition,
            queueId,
            updatedAt = DateTime.UtcNow
        };

        var groupName = QueueHub.GetCustomerGroupName(customerId);

        await _hubContext.Clients
            .Group(groupName)
            .SendAsync(
                "CustomerTicketUpdated",
                notification,
                cancellationToken);

        _logger.LogInformation(
            "Sent ticket update for ticket {TicketId} to customer {CustomerId}.",
            ticketId,
            customerId);
    }
}
