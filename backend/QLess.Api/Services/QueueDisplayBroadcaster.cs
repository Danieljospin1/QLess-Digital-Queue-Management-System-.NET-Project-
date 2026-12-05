
using Microsoft.AspNetCore.SignalR;
using QLess.Api.Hubs;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace QLess.Api.Services;

public class QueueDisplayBroadcaster
{
    private readonly IHubContext<QueueHub> _hubContext;
    private readonly QueueDisplayService _displayService;
    private readonly ILogger<QueueDisplayBroadcaster> _logger;

    public QueueDisplayBroadcaster(
        IHubContext<QueueHub> hubContext,
        QueueDisplayService displayService,
        ILogger<QueueDisplayBroadcaster> logger)
    {
        _hubContext = hubContext;
        _displayService = displayService;
        _logger = logger;
    }

    public async Task BroadcastBranchDisplayAsync(
        int branchId,
        CancellationToken cancellationToken = default)
    {
        if (branchId <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(branchId),
                "Branch ID must be greater than zero.");
        }

        var board = await _displayService.GetBranchDisplayBoardAsync(
            branchId,
            cancellationToken);

        if (board == null)
        {
            _logger.LogWarning(
                "Could not broadcast display board because branch {BranchId} was not found or is inactive.",
                branchId);

            return;
        }

        var groupName = QueueHub.GetBranchDisplayGroupName(branchId);

        await _hubContext.Clients
            .Group(groupName)
            .SendAsync(
                "DisplayBoardUpdated",
                board,
                cancellationToken);

        _logger.LogInformation(
            "Broadcast updated display board for branch {BranchId}.",
            branchId);
    }
}
