
import {
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
} from "@microsoft/signalr";

function getHubUrl() {
  const apiBaseUrl = import.meta.env.VITE_API_BASE_URL || "/api";

  // Axios uses the API base URL ending in /api.
  // The SignalR hub is hosted at /hubs/queue, not /api/hubs/queue.
  return `${apiBaseUrl.replace(/\/api\/?$/, "")}/hubs/queue`;
}

export function createQueueHubConnection() {
  const connection = new HubConnectionBuilder()
    .withUrl(getHubUrl(), {
      accessTokenFactory: () =>
        sessionStorage.getItem("qless_access_token") || "",
    })
    .withAutomaticReconnect()
    .configureLogging(LogLevel.Warning)
    .build();

  return connection;
}

export async function subscribeToBranchDisplay(
  connection,
  branchId
) {
  if (connection.state !== HubConnectionState.Connected) {
    await connection.start();
  }

  await connection.invoke("JoinBranchDisplay", branchId);
}

export async function unsubscribeFromBranchDisplay(
  connection,
  branchId
) {
  if (connection.state === HubConnectionState.Connected) {
    await connection.invoke("LeaveBranchDisplay", branchId);
  }

  if (connection.state !== HubConnectionState.Disconnected) {
    await connection.stop();
  }
}
