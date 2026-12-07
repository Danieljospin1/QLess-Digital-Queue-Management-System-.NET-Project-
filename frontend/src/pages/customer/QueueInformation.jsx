
import { useCallback, useEffect, useMemo, useState } from "react";
import { useLocation, useNavigate } from "react-router-dom";

import customerQueueService from "../../services/customer/customerQueueService";
import {
  createQueueHubConnection,
  subscribeToBranchDisplay,
  unsubscribeFromBranchDisplay,
} from "../../services/customer/queueHubService";

import { HubConnectionState } from "@microsoft/signalr";

import "./QueueInformation.css";

function formatQueueStatus(status) {
  if (!status) return "Unknown";

  return status
    .replaceAll("_", " ")
    .toLowerCase()
    .replace(/\b\w/g, (char) => char.toUpperCase());
}

function QueueInformation() {
  const location = useLocation();
  const navigate = useNavigate();

  const { organization, branch, service } = location.state || {};

  const [queueData, setQueueData] = useState(null);
  const [displayBoard, setDisplayBoard] = useState(null);

  const [joinMethod, setJoinMethod] = useState("ONSITE");

  const [loading, setLoading] = useState(true);
  const [joining, setJoining] = useState(false);
  const [error, setError] = useState("");
  const [signalRError, setSignalRError] = useState("");

  const [joinError, setJoinError] = useState("");

  const loadQueues = useCallback(async () => {
    if (!organization?.organizationId ||
        !branch?.branchId ||
        !service?.serviceId) {
      return;
    }

    try {
      setError("");

      const data =
        await customerQueueService.getServiceQueues(
          organization.organizationId,
          branch.branchId,
          service.serviceId
        );

      setQueueData(data);
    } catch (err) {
      console.error("Failed to load service queues:", err);

      setError(
        err.response?.data?.message ||
        "Unable to load queue information. Please try again."
      );
    } finally {
      setLoading(false);
    }
  }, [organization, branch, service]);

  useEffect(() => {
    if (!organization || !branch || !service) {
      navigate("/customer/find-service", { replace: true });
      return;
    }

    loadQueues();
  }, [organization, branch, service, navigate, loadQueues]);

  // Connect to the public branch display.
  useEffect(() => {
    if (!branch?.branchId || !service?.serviceId) {
      return;
    }

    let connection;
    let cancelled = false;

    const handleDisplayUpdate = (board) => {
      if (cancelled) return;

      if (board?.branchId === branch.branchId) {
        setDisplayBoard(board);
      }
    };

    const connect = async () => {
      try {
        connection = createQueueHubConnection();

        connection.on(
          "DisplayBoardUpdated",
          handleDisplayUpdate
        );

        connection.onreconnected(async () => {
          try {
            await connection.invoke(
              "JoinBranchDisplay",
              branch.branchId
            );
          } catch (err) {
            console.error(
              "Failed to resubscribe to branch display:",
              err
            );
          }
        });

        await subscribeToBranchDisplay(
          connection,
          branch.branchId
        );

        if (!cancelled) {
          setSignalRError("");
        }
      } catch (err) {
        console.error("SignalR connection failed:", err);

        if (!cancelled) {
          setSignalRError(
            "Live updates are temporarily unavailable. Queue information may not be current."
          );
        }
      }
    };

    connect();

    return () => {
      cancelled = true;

      if (connection) {
        connection.off(
          "DisplayBoardUpdated",
          handleDisplayUpdate
        );

        unsubscribeFromBranchDisplay(
          connection,
          branch.branchId
        ).catch((err) => {
          if (
            connection.state !== HubConnectionState.Disconnected
          ) {
            console.error("SignalR cleanup failed:", err);
          }
        });
      }
    };
  }, [branch?.branchId, service?.serviceId]);

  // Only show counters that provide the selected service.
  const counters = useMemo(() => {
    const liveCounters = (displayBoard?.counters || []).filter(
      (counter) =>
        Number(counter.serviceId) === Number(service?.serviceId)
    );

    const initialQueues = queueData?.queues || [];

    if (liveCounters.length > 0) {
      return liveCounters.map((counter) => {
        const initialQueue = initialQueues.find(
          (queue) =>
            Number(queue.counter?.counterId) ===
            Number(counter.counterId)
        );

        return {
          counterId: counter.counterId,
          counterName: counter.counterName,
          counterNumber: counter.counterNumber,

          queueId: counter.queueId ?? initialQueue?.queueId ?? null,
          queueStatus: counter.queueStatus || "NOT_STARTED",

          waitingTickets: counter.waitingTickets ?? 0,
          calledTickets: counter.calledTickets ?? 0,

          completedTickets:
            initialQueue?.completedTickets ?? 0,

          currentTicketNumber:
            counter.currentTicketNumber ??
            initialQueue?.currentTicketNumber ??
            null,

          tickets: counter.tickets || [],
        };
      });
    }

    // Initial API fallback when SignalR has not supplied a board yet.
    return initialQueues.map((queue) => ({
      counterId: queue.counter.counterId,
      counterName: queue.counter.counterName,
      counterNumber: queue.counter.counterNumber,

      queueId: queue.queueId,
      queueStatus: queue.queueStatus,

      waitingTickets: queue.waitingTickets,
      calledTickets: queue.calledTickets,
      completedTickets: queue.completedTickets,

      currentTicketNumber: queue.currentTicketNumber,
      tickets: [],
    }));
  }, [displayBoard, queueData, service?.serviceId]);

  const handleJoinQueue = async () => {
    if (!branch?.branchId || !service?.serviceId) {
      return;
    }

    try {
      setJoining(true);
      setJoinError("");

      const response =
        await customerQueueService.joinQueue(
          branch.branchId,
          service.serviceId,
          joinMethod
        );

      // The dashboard already retrieves the customer's tickets.
      navigate("/customer/dashboard", {
        replace: true,
        state: {
          joinedTicket: response.ticket,
        },
      });
    } catch (err) {
      console.error("Failed to join queue:", err);

      setJoinError(
        err.response?.data?.message ||
        "Unable to join the queue. Please try again."
      );
    } finally {
      setJoining(false);
    }
  };

  if (!organization || !branch || !service) {
    return null;
  }

  return (
    <div className="queue-information-page">

      <div className="queue-information-header">
        <div>
          <button
            className="queue-back-button"
            onClick={() => navigate("/customer/find-service")}
          >
            ← Back to services
          </button>

          <p className="queue-eyebrow">
            QUEUE INFORMATION
          </p>

          <h1>{service.serviceName}</h1>

          <p className="queue-location">
            {organization.organizationName}
            {" · "}
            {branch.branchName}
          </p>
        </div>

        <button
          className="queue-refresh-button"
          onClick={loadQueues}
          disabled={loading}
        >
          Refresh
        </button>
      </div>

      {signalRError && (
        <div className="queue-warning">
          {signalRError}
        </div>
      )}

      {error && (
        <div className="queue-error">
          <p>{error}</p>

          <button onClick={loadQueues}>
            Try again
          </button>
        </div>
      )}

      {loading ? (
        <div className="queue-loading">
          Loading queue information...
        </div>
      ) : (
        <>
          <div className="queue-section-heading">
            <div>
              <h2>Available counters</h2>
              <p>
                Current queue information for this service.
              </p>
            </div>

            <span className="queue-live-indicator">
              Live display
            </span>
          </div>

          {counters.length === 0 ? (
            <div className="queue-empty">
              <h3>No counters available</h3>
              <p>
                There are currently no active counters
                offering this service.
              </p>
            </div>
          ) : (
            <div className="queue-counter-grid">
              {counters.map((counter) => (
                <div
                  className="queue-counter-card"
                  key={counter.counterId}
                >
                  <div className="queue-counter-top">
                    <div>
                      <span className="queue-counter-label">
                        COUNTER {counter.counterNumber}
                      </span>

                      <h3>{counter.counterName}</h3>
                    </div>

                    <span
                      className={`queue-status ${
                        counter.queueStatus === "OPEN"
                          ? "status-open"
                          : counter.queueStatus === "PAUSED"
                          ? "status-paused"
                          : "status-inactive"
                      }`}
                    >
                      {formatQueueStatus(counter.queueStatus)}
                    </span>
                  </div>

                  <div className="queue-current-ticket">
                    <span>Currently called</span>

                    <strong>
                      {counter.currentTicketNumber || "—"}
                    </strong>
                  </div>

                  <div className="queue-counter-stats">
                    <div>
                      <strong>{counter.waitingTickets}</strong>
                      <span>Waiting</span>
                    </div>

                    <div>
                      <strong>{counter.calledTickets}</strong>
                      <span>Called</span>
                    </div>

                    <div>
                      <strong>{counter.completedTickets}</strong>
                      <span>Completed</span>
                    </div>
                  </div>

                  {counter.tickets.length > 0 && (
                    <div className="queue-ticket-list">
                      <h4>Recent active tickets</h4>

                      {counter.tickets.map((ticket, index) => (
                        <div
                          className="queue-ticket-row"
                          key={`${ticket.ticketNumber}-${index}`}
                        >
                          <span>{ticket.ticketNumber}</span>

                          <span>
                            {formatQueueStatus(ticket.status)}
                          </span>
                        </div>
                      ))}
                    </div>
                  )}

                  {!counter.queueId && (
                    <p className="queue-not-started">
                      This counter has not started its queue today.
                    </p>
                  )}
                </div>
              ))}
            </div>
          )}

          <section className="queue-join-section">
            <div>
              <p className="queue-eyebrow">NEXT STEP</p>

              <h2>Join this service queue</h2>

              <p>
                Choose how you are accessing the service.
                The system will automatically select an eligible
                counter with the shortest waiting queue.
              </p>
            </div>

            <div className="queue-join-options">
              <label
                className={
                  joinMethod === "REMOTE"
                    ? "join-option selected"
                    : "join-option"
                }
              >
                <input
                  type="radio"
                  name="joinMethod"
                  value="REMOTE"
                  checked={joinMethod === "REMOTE"}
                  onChange={() => setJoinMethod("REMOTE")}
                />

                <span>
                  <strong>Remote</strong>
                  <small>
                    Join without being physically at the branch.
                  </small>
                </span>
              </label>

              <label
                className={
                  joinMethod === "ONSITE"
                    ? "join-option selected"
                    : "join-option"
                }
              >
                <input
                  type="radio"
                  name="joinMethod"
                  value="ONSITE"
                  checked={joinMethod === "ONSITE"}
                  onChange={() => setJoinMethod("ONSITE")}
                />

                <span>
                  <strong>Onsite</strong>
                  <small>
                    Join while physically at the branch.
                  </small>
                </span>
              </label>
            </div>

            {joinError && (
              <div className="queue-error">
                {joinError}
              </div>
            )}

            <button
              className="queue-join-button"
              onClick={handleJoinQueue}
              disabled={joining || counters.length === 0}
            >
              {joining ? "Joining queue..." : "Join queue"}
            </button>
          </section>
        </>
      )}
    </div>
  );
}

export default QueueInformation;
