import { useCallback, useEffect, useState } from "react";
import employeeService from "../../services/employeeService";
import "./EmployeeQueue.css";

function read(obj, camel, pascal = camel) {
  return obj?.[camel] ?? obj?.[pascal];
}

function getErrorMessage(error) {
  return (
    error?.response?.data?.message ||
    error?.response?.data?.title ||
    error?.message ||
    "Something went wrong. Please try again."
  );
}

function StatCard({ label, value, description }) {
  return (
    <div className="employee-queue-stat">
      <span className="employee-queue-stat-label">{label}</span>
      <strong>{value}</strong>
      <span className="employee-queue-stat-description">
        {description}
      </span>
    </div>
  );
}

function StatusBadge({ status }) {
  const normalized = String(status || "NOT STARTED").toUpperCase();

  return (
    <span
      className={`employee-queue-status employee-queue-status-${normalized
        .toLowerCase()
        .replaceAll(" ", "-")}`}
    >
      {normalized.replaceAll("_", " ")}
    </span>
  );
}

export default function EmployeeQueue() {
  const [queue, setQueue] = useState(null);
  const [counterIsActive, setCounterIsActive] = useState(false);
  const [serviceIsActive, setServiceIsActive] = useState(false);

  const [loading, setLoading] = useState(true);
  const [refreshing, setRefreshing] = useState(false);
  const [busyAction, setBusyAction] = useState("");
  const [error, setError] = useState("");
  const [notice, setNotice] = useState(null);

  const loadQueue = useCallback(async (initial = false) => {
    if (initial) {
      setLoading(true);
    } else {
      setRefreshing(true);
    }

    setError("");

    try {
      const result = await employeeService.getCurrentQueue();

      const currentQueue = read(result, "queue");

      setQueue(currentQueue ?? null);
      setCounterIsActive(Boolean(read(result, "counterIsActive")));
      setServiceIsActive(Boolean(read(result, "serviceIsActive")));
    } catch (err) {
      setError(getErrorMessage(err));
    } finally {
      setLoading(false);
      setRefreshing(false);
    }
  }, []);

  useEffect(() => {
    loadQueue(true);
  }, [loadQueue]);

  const hasQueueToday = Boolean(read(queue, "hasQueueToday"));
  const queueStatus = hasQueueToday
    ? String(read(queue, "queueStatus") || "UNKNOWN").toUpperCase()
    : "NOT_STARTED";

  const assignmentActive = counterIsActive && serviceIsActive;

  const performAction = async (actionName, action, confirmation = false) => {
    if (busyAction) return;

    if (confirmation) {
      const confirmed = window.confirm(
        "Are you sure you want to end today's queue? Any unfinished tickets will remain unfinished."
      );

      if (!confirmed) return;
    }

    setBusyAction(actionName);
    setNotice(null);
    setError("");

    try {
      const result = await action();

      const message =
        read(result, "message") ||
        `${actionName} completed successfully.`;

      setNotice({
        type: "success",
        message,
      });

      await loadQueue(false);
    } catch (err) {
      setNotice({
        type: "error",
        message: getErrorMessage(err),
      });
    } finally {
      setBusyAction("");
    }
  };

  const waitingTickets = Number(read(queue, "waitingTickets") ?? 0);
  const calledTickets = Number(read(queue, "calledTickets") ?? 0);
  const completedTickets = Number(read(queue, "completedTickets") ?? 0);
  const skippedTickets = Number(read(queue, "skippedTickets") ?? 0);
  const cancelledTickets = Number(read(queue, "cancelledTickets") ?? 0);
  const totalTickets = Number(read(queue, "totalTickets") ?? 0);

  const counterName = read(queue, "counterName") || "Not assigned";
  const counterNumber = read(queue, "counterNumber");
  const serviceName = read(queue, "serviceName") || "Not assigned";
  const queueDate = read(queue, "queueDate");

  const isBusy = Boolean(busyAction) || refreshing;

  if (loading) {
    return (
      <div className="employee-queue-page">
        <div className="employee-queue-loading">
          Loading your queue...
        </div>
      </div>
    );
  }

  return (
    <div className="employee-queue-page">
      <div className="employee-queue-header">
        <div>
          <h1>My Queue</h1>
          <p>Manage customer flow at your assigned counter.</p>
        </div>

        <button
          type="button"
          className="employee-queue-refresh"
          onClick={() => loadQueue(false)}
          disabled={isBusy}
        >
          {refreshing ? "Refreshing..." : "Refresh"}
        </button>
      </div>

      {error && (
        <div className="employee-queue-alert employee-queue-alert-error">
          <span>{error}</span>
          <button type="button" onClick={() => loadQueue(false)}>
            Retry
          </button>
        </div>
      )}

      {notice && (
        <div
          className={`employee-queue-alert employee-queue-alert-${notice.type}`}
        >
          {notice.message}
        </div>
      )}

      <section className="employee-queue-assignment">
        <div>
          <span className="employee-queue-overline">ASSIGNED COUNTER</span>
          <h2>{counterName}</h2>
          {counterNumber != null && (
            <p>Counter number: {counterNumber}</p>
          )}
        </div>

        <div>
          <span className="employee-queue-overline">SERVICE</span>
          <h2>{serviceName}</h2>
        </div>

        <div className="employee-queue-assignment-status">
          <span className="employee-queue-overline">QUEUE STATUS</span>
          <StatusBadge status={queueStatus} />
          {queueDate && (
            <p>
              Date:{" "}
              {new Date(queueDate).toLocaleDateString()}
            </p>
          )}
        </div>
      </section>

      {!assignmentActive && (
        <div className="employee-queue-alert employee-queue-alert-warning">
          Your assigned counter or service is inactive. Contact your
          administrator before operating the queue.
        </div>
      )}

      <section className="employee-queue-stats">
        <StatCard
          label="Total tickets"
          value={totalTickets}
          description="Tickets created today"
        />

        <StatCard
          label="Waiting"
          value={waitingTickets}
          description="Customers awaiting service"
        />

        <StatCard
          label="Called"
          value={calledTickets}
          description="Currently called tickets"
        />

        <StatCard
          label="Completed"
          value={completedTickets}
          description="Customers served"
        />

        <StatCard
          label="Skipped"
          value={skippedTickets}
          description="Skipped tickets"
        />

        <StatCard
          label="Cancelled"
          value={cancelledTickets}
          description="Cancelled tickets"
        />
      </section>

      <section className="employee-queue-control">
        <div className="employee-queue-control-heading">
          <div>
            <h2>Queue operations</h2>
            <p>Control the queue assigned to your counter.</p>
          </div>

          <StatusBadge status={queueStatus} />
        </div>

        {queueStatus === "NOT_STARTED" && (
          <div className="employee-queue-start-state">
            <h3>Your queue has not started today</h3>
            <p>
              Start the queue when your counter is ready to receive
              customers.
            </p>

            <button
              type="button"
              className="employee-queue-button employee-queue-button-primary"
              disabled={!assignmentActive || Boolean(busyAction)}
              onClick={() =>
                performAction(
                  "Start queue",
                  () => employeeService.startQueue()
                )
              }
            >
              {busyAction === "Start queue"
                ? "Starting..."
                : "Start queue"}
            </button>
          </div>
        )}

        {queueStatus === "OPEN" && (
          <div className="employee-queue-open-state">
            <div className="employee-queue-open-message">
              <span className="employee-queue-live-indicator" />
              <div>
                <h3>Queue is running</h3>
                <p>
                  You can call the next waiting customer or pause
                  the queue.
                </p>
              </div>
            </div>

            <div className="employee-queue-actions">
              <button
                type="button"
                className="employee-queue-button employee-queue-button-primary"
                disabled={isBusy || !assignmentActive}
                onClick={() =>
                  performAction(
                    "Next customer",
                    () => employeeService.nextCustomer()
                  )
                }
              >
                {busyAction === "Next customer"
                  ? "Processing..."
                  : "Next customer"}
              </button>

              <button
                type="button"
                className="employee-queue-button employee-queue-button-secondary"
                disabled={isBusy}
                onClick={() =>
                  performAction(
                    "Pause queue",
                    () => employeeService.pauseQueue()
                  )
                }
              >
                {busyAction === "Pause queue"
                  ? "Pausing..."
                  : "Pause queue"}
              </button>

              <button
                type="button"
                className="employee-queue-button employee-queue-button-danger"
                disabled={isBusy}
                onClick={() =>
                  performAction(
                    "End queue",
                    () => employeeService.endQueue(),
                    true
                  )
                }
              >
                {busyAction === "End queue"
                  ? "Ending..."
                  : "End queue"}
              </button>
            </div>
          </div>
        )}

        {queueStatus === "PAUSED" && (
          <div className="employee-queue-paused-state">
            <h3>Queue is paused</h3>
            <p>
              Customer processing is temporarily stopped. Resume
              the queue when you are ready.
            </p>

            <div className="employee-queue-actions">
              <button
                type="button"
                className="employee-queue-button employee-queue-button-primary"
                disabled={isBusy || !assignmentActive}
                onClick={() =>
                  performAction(
                    "Resume queue",
                    () => employeeService.resumeQueue()
                  )
                }
              >
                {busyAction === "Resume queue"
                  ? "Resuming..."
                  : "Resume queue"}
              </button>

              <button
                type="button"
                className="employee-queue-button employee-queue-button-danger"
                disabled={isBusy}
                onClick={() =>
                  performAction(
                    "End queue",
                    () => employeeService.endQueue(),
                    true
                  )
                }
              >
                End queue
              </button>
            </div>
          </div>
        )}

        {queueStatus === "CLOSED" && (
          <div className="employee-queue-closed-state">
            <h3>Today's queue is closed</h3>
            <p>
              Queue operations have ended for today. You can review
              the statistics above.
            </p>
          </div>
        )}

        {![
          "NOT_STARTED",
          "OPEN",
          "PAUSED",
          "CLOSED",
        ].includes(queueStatus) && (
          <div className="employee-queue-closed-state">
            <h3>Queue status unavailable</h3>
            <p>
              The API returned an unexpected queue status:
              {" "}{queueStatus}.
            </p>
          </div>
        )}
      </section>

      {hasQueueToday && (
        <section className="employee-queue-summary">
          <h2>Today's activity</h2>
          <p>
            Your counter has processed {completedTickets} customers
            out of {totalTickets} tickets created today.
          </p>

          <div className="employee-queue-progress">
            <div
              style={{
                width: `${
                  totalTickets > 0
                    ? Math.min(
                        100,
                        (completedTickets / totalTickets) * 100
                      )
                    : 0
                }%`,
              }}
            />
          </div>

          <span>
            {totalTickets > 0
              ? Math.round(
                  (completedTickets / totalTickets) * 100
                )
              : 0}
            % completed
          </span>
        </section>
      )}
    </div>
  );
}