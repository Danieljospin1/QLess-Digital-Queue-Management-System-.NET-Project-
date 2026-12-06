
import {
  useCallback,
  useEffect,
  useMemo,
  useRef,
  useState,
} from "react";

import {
  HubConnectionBuilder,
  HubConnectionState,
} from "@microsoft/signalr";

import branchService from "../../services/admin/branchService";
import adminQueueMonitoringService from "../../services/admin/adminQueueMonitoringService";

import "./Queues.css";

const read = (obj, camel, pascal = camel) =>
  obj?.[camel] ?? obj?.[pascal];

const getErrorMessage = (error, fallback) =>
  error?.response?.data?.message || fallback;

const getHubUrl = () => {
  const apiBase =
    import.meta.env.VITE_API_BASE_URL || "/api";

  const url = new URL(apiBase, window.location.origin);

  url.pathname = url.pathname.replace(/\/api\/?$/i, "");

  url.pathname = `${url.pathname.replace(/\/$/, "")}/hubs/queue`;

  url.search = "";
  url.hash = "";

  return url.toString();
};

const normalizeQueue = (queue) => ({
  queueId: read(queue, "queueId", "QueueId"),
  queueDate: read(queue, "queueDate", "QueueDate"),
  queueStatus: read(queue, "queueStatus", "QueueStatus"),
  createdAt: read(queue, "createdAt", "CreatedAt"),

  counterId: read(queue, "counterId", "CounterId"),
  counterName: read(queue, "counterName", "CounterName"),
  counterNumber: read(queue, "counterNumber", "CounterNumber"),

  branchId: read(queue, "branchId", "BranchId"),
  branchName: read(queue, "branchName", "BranchName"),

  serviceId: read(queue, "serviceId", "ServiceId"),
  serviceName: read(queue, "serviceName", "ServiceName"),

  employeeId: read(queue, "employeeId", "EmployeeId"),
  employeeName: read(queue, "employeeName", "EmployeeName"),

  totalTickets: Number(
    read(queue, "totalTickets", "TotalTickets") ?? 0
  ),

  waitingCount: Number(
    read(queue, "waitingCount", "WaitingCount") ?? 0
  ),

  calledCount: Number(
    read(queue, "calledCount", "CalledCount") ?? 0
  ),

  completedCount: Number(
    read(queue, "completedCount", "CompletedCount") ?? 0
  ),

  cancelledCount: Number(
    read(queue, "cancelledCount", "CancelledCount") ?? 0
  ),

  skippedCount: Number(
    read(queue, "skippedCount", "SkippedCount") ?? 0
  ),
});

const normalizeBranch = (branch) => ({
  branchId: read(branch, "branchId", "BranchId"),
  branchName: read(branch, "branchName", "BranchName"),
  isActive: read(branch, "isActive", "IsActive"),
});

const formatDate = (value) => {
  if (!value) return "—";

  const date = new Date(value);

  if (Number.isNaN(date.getTime())) return "—";

  return date.toLocaleDateString();
};

const formatTime = (value) => {
  if (!value) return "—";

  const date = new Date(value);

  if (Number.isNaN(date.getTime())) return "—";

  return date.toLocaleTimeString([], {
    hour: "2-digit",
    minute: "2-digit",
  });
};

export default function Queues() {
  const [branches, setBranches] = useState([]);
  const [queues, setQueues] = useState([]);

  const [branchFilter, setBranchFilter] = useState("ALL");
  const [search, setSearch] = useState("");

  const [loading, setLoading] = useState(true);
  const [refreshing, setRefreshing] = useState(false);

  const [error, setError] = useState("");
  const [branchError, setBranchError] = useState("");

  const [signalRStatus, setSignalRStatus] =
    useState("connecting");

  const [lastUpdated, setLastUpdated] = useState(null);

  const connectionRef = useRef(null);
  const refreshRef = useRef(null);

  // --------------------------------------------------
  // Load branches
  // --------------------------------------------------

  useEffect(() => {
    let mounted = true;

    const loadBranches = async () => {
      try {
        const data = await branchService.getAll();

        if (mounted) {
          setBranches(
            Array.isArray(data)
              ? data.map(normalizeBranch)
              : []
          );
        }
      } catch (err) {
        if (mounted) {
          setBranchError(
            getErrorMessage(
              err,
              "Unable to load organization branches."
            )
          );
        }
      }
    };

    loadBranches();

    return () => {
      mounted = false;
    };
  }, []);

  // --------------------------------------------------
  // Load queue monitoring data
  // --------------------------------------------------

  const loadQueues = useCallback(
    async ({ silent = false } = {}) => {
      if (silent) {
        setRefreshing(true);
      } else {
        setLoading(true);
      }

      setError("");

      try {
        const branchId =
          branchFilter === "ALL"
            ? null
            : Number(branchFilter);

        const response =
          await adminQueueMonitoringService.getAll(branchId);

        const queueData = read(
          response,
          "queues",
          "Queues"
        );

        setQueues(
          Array.isArray(queueData)
            ? queueData.map(normalizeQueue)
            : []
        );

        setLastUpdated(new Date());
      } catch (err) {
        setError(
          getErrorMessage(
            err,
            "Unable to load queue monitoring data."
          )
        );
      } finally {
        setLoading(false);
        setRefreshing(false);
      }
    },
    [branchFilter]
  );

  useEffect(() => {
    loadQueues();
  }, [loadQueues]);

  // Keep the latest refresh function available to SignalR.
  refreshRef.current = () =>
    loadQueues({ silent: true });

  // --------------------------------------------------
  // SignalR connection
  // --------------------------------------------------

  useEffect(() => {
    let disposed = false;

    const selectedBranches =
      branchFilter === "ALL"
        ? branches
            .filter((branch) => branch.isActive)
            .map((branch) => Number(branch.branchId))
        : branches
            .filter(
              (branch) =>
                Number(branch.branchId) ===
                  Number(branchFilter) &&
                branch.isActive
            )
            .map((branch) => Number(branch.branchId));

    const uniqueBranchIds = [...new Set(selectedBranches)];

    const connection = new HubConnectionBuilder()
      .withUrl(getHubUrl(), {
        accessTokenFactory: () =>
          sessionStorage.getItem("qless_access_token") || "",
      })
      .withAutomaticReconnect()
      .build();

    connectionRef.current = connection;

    // Receive updates from the existing public display hub.
    connection.on("DisplayBoardUpdated", () => {
      if (!disposed) {
        refreshRef.current?.();
      }
    });

    const subscribeToBranches = async () => {
      if (
        disposed ||
        connection.state !== HubConnectionState.Connected
      ) {
        return;
      }

      for (const branchId of uniqueBranchIds) {
        if (disposed) return;

        try {
          await connection.invoke(
            "JoinBranchDisplay",
            branchId
          );
        } catch (err) {
          console.error(
            `Unable to subscribe to branch ${branchId}:`,
            err
          );
        }
      }
    };

    connection.onreconnecting(() => {
      if (!disposed) {
        setSignalRStatus("reconnecting");
      }
    });

    connection.onreconnected(async () => {
      if (disposed) return;

      setSignalRStatus("connected");

      // SignalR groups are not preserved after reconnecting.
      await subscribeToBranches();

      refreshRef.current?.();
    });

    connection.onclose(() => {
      if (!disposed) {
        setSignalRStatus("disconnected");
      }
    });

    const startConnection = async () => {
      try {
        await connection.start();

        if (disposed) return;

        setSignalRStatus("connected");

        await subscribeToBranches();
      } catch (err) {
        if (!disposed) {
          setSignalRStatus("disconnected");

          console.error(
            "SignalR connection failed:",
            err
          );
        }
      }
    };

    startConnection();

    return () => {
      disposed = true;

      connection.off("DisplayBoardUpdated");

      const leaveSubscriptions = async () => {
        if (
          connection.state === HubConnectionState.Connected
        ) {
          for (const branchId of uniqueBranchIds) {
            try {
              await connection.invoke(
                "LeaveBranchDisplay",
                branchId
              );
            } catch {
              // The connection may already be closing.
            }
          }
        }

        await connection.stop();
      };

      leaveSubscriptions();

      if (connectionRef.current === connection) {
        connectionRef.current = null;
      }
    };
  }, [branchFilter, branches]);

  // --------------------------------------------------
  // Fallback refresh every 30 seconds
  // --------------------------------------------------

  useEffect(() => {
    const interval = window.setInterval(() => {
      refreshRef.current?.();
    }, 30000);

    return () => {
      window.clearInterval(interval);
    };
  }, []);

  // --------------------------------------------------
  // Summary metrics
  // --------------------------------------------------

  const stats = useMemo(() => {
    return queues.reduce(
      (result, queue) => {
        result.totalQueues += 1;

        if (queue.queueStatus === "OPEN") {
          result.openQueues += 1;
        }

        result.waiting += queue.waitingCount;
        result.called += queue.calledCount;
        result.completed += queue.completedCount;

        return result;
      },
      {
        totalQueues: 0,
        openQueues: 0,
        waiting: 0,
        called: 0,
        completed: 0,
      }
    );
  }, [queues]);

  // --------------------------------------------------
  // Filter queues
  // --------------------------------------------------

  const filteredQueues = useMemo(() => {
    const term = search.trim().toLowerCase();

    if (!term) return queues;

    return queues.filter((queue) => {
      return (
        queue.counterName?.toLowerCase().includes(term) ||
        queue.branchName?.toLowerCase().includes(term) ||
        queue.serviceName?.toLowerCase().includes(term) ||
        queue.employeeName?.toLowerCase().includes(term) ||
        String(queue.counterNumber).includes(term)
      );
    });
  }, [queues, search]);

  // --------------------------------------------------
  // Render
  // --------------------------------------------------

  return (
    <div className="queues-page">
      <div className="queues-header">
        <div>
          <h1>Queue Monitoring</h1>

          <p>
            Monitor queue activity across your organization
            and its branches.
          </p>
        </div>

        <div className="queues-header-actions">
          <span
            className={`queues-live-status ${signalRStatus}`}
          >
            <span className="queues-live-indicator" />

            {signalRStatus === "connected"
              ? "Live updates connected"
              : signalRStatus === "reconnecting"
                ? "Reconnecting..."
                : "Live updates unavailable"}
          </span>

          <button
            className="queues-refresh-btn"
            onClick={() => loadQueues({ silent: true })}
            disabled={refreshing}
          >
            {refreshing ? "Refreshing..." : "Refresh"}
          </button>
        </div>
      </div>

      {error && (
        <div className="queues-alert error">
          {error}
        </div>
      )}

      {branchError && (
        <div className="queues-alert warning">
          {branchError}
        </div>
      )}

      <div className="queues-filter-bar">
        <div className="queues-branch-selector">
          <label htmlFor="queue-branch-filter">
            Monitor branch
          </label>

          <select
            id="queue-branch-filter"
            value={branchFilter}
            onChange={(event) =>
              setBranchFilter(event.target.value)
            }
          >
            <option value="ALL">All branches</option>

            {branches.map((branch) => (
              <option
                key={branch.branchId}
                value={branch.branchId}
              >
                {branch.branchName}
                {!branch.isActive ? " (Inactive)" : ""}
              </option>
            ))}
          </select>
        </div>

        <div className="queues-search">
          <input
            type="search"
            placeholder="Search counter, service, branch..."
            value={search}
            onChange={(event) =>
              setSearch(event.target.value)
            }
          />
        </div>
      </div>

      <div className="queues-stats">
        <div className="queues-stat-card">
          <span>Total queues</span>
          <strong>{stats.totalQueues}</strong>
          <small>Today's queues</small>
        </div>

        <div className="queues-stat-card">
          <span>Open queues</span>
          <strong>{stats.openQueues}</strong>
          <small>Currently operating</small>
        </div>

        <div className="queues-stat-card">
          <span>Waiting tickets</span>
          <strong>{stats.waiting}</strong>
          <small>Awaiting service</small>
        </div>

        <div className="queues-stat-card">
          <span>Called tickets</span>
          <strong>{stats.called}</strong>
          <small>Currently called</small>
        </div>

        <div className="queues-stat-card">
          <span>Completed tickets</span>
          <strong>{stats.completed}</strong>
          <small>Successfully served</small>
        </div>
      </div>

      <div className="queues-table-heading">
        <div>
          <h2>Active branch queues</h2>

          <p>
            Showing {filteredQueues.length} of {queues.length} queues
          </p>
        </div>

        {lastUpdated && (
          <span className="queues-last-updated">
            Last updated: {formatTime(lastUpdated)}
          </span>
        )}
      </div>

      <div className="queues-table-container">
        {loading ? (
          <div className="queues-empty">
            Loading queue information...
          </div>
        ) : filteredQueues.length === 0 ? (
          <div className="queues-empty">
            <h3>No queues found</h3>

            <p>
              No queues have been started for the selected
              branch today, or no queues match your search.
            </p>
          </div>
        ) : (
          <table className="queues-table">
            <thead>
              <tr>
                <th>Counter</th>
                <th>Branch</th>
                <th>Service</th>
                <th>Employee</th>
                <th>Status</th>
                <th>Total</th>
                <th>Waiting</th>
                <th>Called</th>
                <th>Completed</th>
                <th>Cancelled</th>
                <th>Skipped</th>
              </tr>
            </thead>

            <tbody>
              {filteredQueues.map((queue) => (
                <tr key={queue.queueId}>
                  <td>
                    <strong>{queue.counterName}</strong>
                    <small>
                      Number {queue.counterNumber}
                    </small>
                  </td>

                  <td>{queue.branchName}</td>

                  <td>{queue.serviceName}</td>

                  <td>
                    {queue.employeeName || (
                      <span className="queues-unassigned">
                        Not assigned
                      </span>
                    )}
                  </td>

                  <td>
                    <span
                      className={`queues-status ${queue.queueStatus?.toLowerCase()}`}
                    >
                      {queue.queueStatus?.replaceAll("_", " ") ||
                        "Unknown"}
                    </span>
                  </td>

                  <td>{queue.totalTickets}</td>
                  <td>{queue.waitingCount}</td>
                  <td>{queue.calledCount}</td>
                  <td>{queue.completedCount}</td>
                  <td>{queue.cancelledCount}</td>
                  <td>{queue.skippedCount}</td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </div>

      <div className="queues-footer">
        <span>
          Queue date: {formatDate(queues[0]?.queueDate)}
        </span>

        <span>
          Live updates are provided through the branch display
          notification channel.
        </span>
      </div>
    </div>
  );
}
