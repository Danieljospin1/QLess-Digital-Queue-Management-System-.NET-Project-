
import { useEffect, useState } from "react";
import { useParams } from "react-router-dom";
import {
  HubConnectionState,
} from "@microsoft/signalr";

import {
  createQueueHubConnection,
  subscribeToBranchDisplay,
} from "../../services/customer/queueHubService";

import "./BranchQueueDisplay.css";

function formatTime(value) {
  if (!value) return "--:--";

  return new Date(value).toLocaleTimeString([], {
    hour: "2-digit",
    minute: "2-digit",
  });
}

function getStatusLabel(status) {
  switch ((status || "").toUpperCase()) {
    case "OPEN":
      return "ACTIVE";
    case "PAUSED":
      return "PAUSED";
    case "ENDED":
      return "CLOSED";
    case "NOT_STARTED":
      return "NOT STARTED";
    default:
      return status || "UNKNOWN";
  }
}

function CounterCard({ counter }) {
  const waitingTickets = counter.tickets.filter(
    (ticket) => ticket.status?.toUpperCase() === "WAITING"
  );

  const status = (counter.queueStatus || "").toUpperCase();

  return (
    <article className="public-counter-card">
      <div className="public-counter-header">
        <div>
          <span className="public-counter-number">
            COUNTER {String(counter.counterNumber).padStart(2, "0")}
          </span>

          <h2>{counter.counterName}</h2>
          <p>{counter.serviceName}</p>
        </div>

        <span className={`public-queue-status status-${status.toLowerCase()}`}>
          {getStatusLabel(status)}
        </span>
      </div>

      <div className="public-current-ticket">
        <span className="public-section-label">
          NOW SERVING
        </span>

        <strong>
          {counter.currentTicketNumber || "---"}
        </strong>
      </div>

      <div className="public-counter-stats">
        <div>
          <strong>{counter.waitingTickets}</strong>
          <span>Waiting</span>
        </div>

        <div>
          <strong>{counter.calledTickets}</strong>
          <span>Called</span>
        </div>
      </div>

      <div className="public-upcoming-section">
        <h3>UPCOMING TICKETS</h3>

        {waitingTickets.length > 0 ? (
          <div className="public-ticket-list">
            {waitingTickets.map((ticket) => (
              <div
                className="public-ticket-item"
                key={`${counter.counterId}-${ticket.queuePosition}`}
              >
                <span>{ticket.ticketNumber}</span>
                <small>Waiting</small>
              </div>
            ))}
          </div>
        ) : (
          <p className="public-no-tickets">
            No waiting tickets
          </p>
        )}
      </div>
    </article>
  );
}

export default function BranchQueueDisplay() {
  const { branchId } = useParams();

  const [board, setBoard] = useState(null);
  const [connectionStatus, setConnectionStatus] =
    useState("CONNECTING");
  const [error, setError] = useState("");

  useEffect(() => {
    const parsedBranchId = Number(branchId);

    if (!Number.isInteger(parsedBranchId) || parsedBranchId <= 0) {
      setError("Invalid branch ID.");
      setConnectionStatus("DISCONNECTED");
      return;
    }

    let mounted = true;
    let connection;

    const updateBoard = (updatedBoard) => {
      if (mounted) {
        setBoard(updatedBoard);
        setError("");
      }
    };

    const startConnection = async () => {
      try {
        connection = createQueueHubConnection();

        // Listen before connecting so the initial snapshot is not missed.
        connection.on("DisplayBoardUpdated", updateBoard);

        connection.onreconnecting(() => {
          if (mounted) {
            setConnectionStatus("RECONNECTING");
          }
        });

        connection.onreconnected(async () => {
          if (!mounted) return;

          setConnectionStatus("CONNECTED");

          try {
            // SignalR groups are not preserved after reconnection.
            await connection.invoke(
              "JoinBranchDisplay",
              parsedBranchId
            );
          } catch (err) {
            console.error(
              "Failed to rejoin branch display:",
              err
            );

            if (mounted) {
              setConnectionStatus("RECONNECTING");
            }
          }
        });

        connection.onclose(() => {
          if (mounted) {
            setConnectionStatus("DISCONNECTED");
          }
        });

        await subscribeToBranchDisplay(
          connection,
          parsedBranchId
        );

        if (mounted) {
          setConnectionStatus("CONNECTED");
        }
      } catch (err) {
        console.error("Public display connection failed:", err);

        if (mounted) {
          setError(
            "Unable to connect to the live queue display. Please try again."
          );
          setConnectionStatus("DISCONNECTED");
        }
      }
    };

    startConnection();

    return () => {
      mounted = false;

      if (connection) {
        connection.off("DisplayBoardUpdated", updateBoard);

        if (
          connection.state !== HubConnectionState.Disconnected
        ) {
          connection.stop().catch((err) => {
            console.error("SignalR cleanup failed:", err);
          });
        }
      }
    };
  }, [branchId]);

  const handleFullscreen = async () => {
    try {
      if (!document.fullscreenElement) {
        await document.documentElement.requestFullscreen();
      } else {
        await document.exitFullscreen();
      }
    } catch (err) {
      console.error("Fullscreen operation failed:", err);
    }
  };

  if (error && !board) {
    return (
      <main className="public-display-state">
        <h1>QLess Queue Display</h1>
        <p>{error}</p>
        <button onClick={() => window.location.reload()}>
          Retry Connection
        </button>
      </main>
    );
  }

  if (!board) {
    return (
      <main className="public-display-state">
        <div className="public-loading-spinner" />
        <h1>QLess Queue Display</h1>
        <p>Connecting to branch queue...</p>
      </main>
    );
  }

  return (
    <main className="public-display">
      <header className="public-display-header">
        <div className="public-brand">
          <div className="public-logo">Q</div>

          <div>
            <h1>QLess</h1>
            <span>LIVE QUEUE DISPLAY</span>
          </div>
        </div>

        <div className="public-branch-info">
          <h2>{board.branchName}</h2>
          <p>{board.organizationName}</p>
        </div>

        <div className="public-display-controls">
          <div className="public-live-indicator">
            <span
              className={`public-live-dot ${connectionStatus.toLowerCase()}`}
            />
            {connectionStatus}
          </div>

          <button
            className="public-fullscreen-button"
            onClick={handleFullscreen}
          >
            Full Screen
          </button>
        </div>
      </header>

      <section className="public-display-summary">
        <div>
          <span>ACTIVE COUNTERS</span>
          <strong>{board.counters.length}</strong>
        </div>

        <div>
          <span>TOTAL WAITING</span>
          <strong>
            {board.counters.reduce(
              (total, counter) =>
                total + counter.waitingTickets,
              0
            )}
          </strong>
        </div>

        <div>
          <span>CURRENTLY CALLED</span>
          <strong>
            {board.counters.reduce(
              (total, counter) =>
                total + counter.calledTickets,
              0
            )}
          </strong>
        </div>

        <div>
          <span>LAST UPDATED</span>
          <strong className="public-update-time">
            {formatTime(board.serverTime)}
          </strong>
        </div>
      </section>

      <section className="public-counters-section">
        <div className="public-section-heading">
          <div>
            <h2>Counter Overview</h2>
            <p>Live ticket information across this branch</p>
          </div>

          <span>{board.counters.length} Counters</span>
        </div>

        {board.counters.length > 0 ? (
          <div className="public-counters-grid">
            {board.counters.map((counter) => (
              <CounterCard
                key={counter.counterId}
                counter={counter}
              />
            ))}
          </div>
        ) : (
          <div className="public-empty-state">
            No active counters are configured for this branch.
          </div>
        )}
      </section>

      <footer className="public-display-footer">
        <span>
          {board.organizationName} · {board.branchName}
        </span>

        <span>
          Queue date:{" "}
          {new Date(board.queueDate).toLocaleDateString()}
        </span>

        <span>Powered by QLess</span>
      </footer>
    </main>
  );
}
