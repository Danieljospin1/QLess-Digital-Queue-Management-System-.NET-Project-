
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using QLess.Api.Services;

using System.Threading;
using System.Threading.Tasks;

namespace QLess.Api.Hubs;

[AllowAnonymous]
public class QueueHub : Hub
{
    private readonly QueueDisplayService _displayService;
    private readonly ILogger<QueueHub> _logger;

    public QueueHub(
        QueueDisplayService displayService,
        ILogger<QueueHub> logger)
    {
        _displayService = displayService;
        _logger = logger;
    }

    // Automatically subscribe authenticated customers to their own
    // private notification group.
    public override async Task OnConnectedAsync()
    {
        var user = Context.User;

        if (user?.Identity?.IsAuthenticated == true &&
            user.IsInRole("CUSTOMER") &&
            int.TryParse(user.FindFirst("sub")?.Value, out int customerId) &&
            customerId > 0)
        {
            await Groups.AddToGroupAsync(
                Context.ConnectionId,
                GetCustomerGroupName(customerId),
                Context.ConnectionAborted);

            _logger.LogInformation(
                "Customer {CustomerId} connected to private SignalR notifications.",
                customerId);
        }

        await base.OnConnectedAsync();
    }

    // PUBLIC: Subscribe to a branch's large-screen display.
    public async Task JoinBranchDisplay(int branchId)
    {
        if (branchId <= 0)
            throw new HubException("Invalid branch ID.");

        var groupName = GetBranchDisplayGroupName(branchId);

        await Groups.AddToGroupAsync(
            Context.ConnectionId,
            groupName,
            Context.ConnectionAborted);

        try
        {
            var board = await _displayService.GetBranchDisplayBoardAsync(
                branchId,
                Context.ConnectionAborted);

            if (board == null)
            {
                throw new HubException(
                    "The requested branch does not exist or is inactive.");
            }

            await Clients.Caller.SendAsync(
                "DisplayBoardUpdated",
                board,
                Context.ConnectionAborted);

            _logger.LogInformation(
                "Connection {ConnectionId} subscribed to branch {BranchId} display.",
                Context.ConnectionId,
                branchId);
        }
        catch
        {
            await Groups.RemoveFromGroupAsync(
                Context.ConnectionId,
                groupName,
                CancellationToken.None);

            throw;
        }
    }

    public async Task LeaveBranchDisplay(int branchId)
    {
        if (branchId <= 0)
            return;

        await Groups.RemoveFromGroupAsync(
            Context.ConnectionId,
            GetBranchDisplayGroupName(branchId),
            Context.ConnectionAborted);

        _logger.LogInformation(
            "Connection {ConnectionId} left branch {BranchId} display.",
            Context.ConnectionId,
            branchId);
    }

    public static string GetBranchDisplayGroupName(int branchId)
        => $"branch-display-{branchId}";

    public static string GetCustomerGroupName(int customerId)
        => $"customer-{customerId}";
}
