
import { useCallback, useEffect, useState } from "react";
import customerTicketService from "../../services/customer/customerTicketService";
import { createQueueHubConnection } from "../../services/customer/queueHubService";
import "./CustomerActiveTicket.css";

function formatDate(date) {
  if (!date) return "—";

  return new Date(date).toLocaleString([], {
    dateStyle: "medium",
    timeStyle: "short",
  });
}

function StatusBadge({ status }) {
  const normalized = status?.toUpperCase() || "UNKNOWN";

  return (
    <span className={`active-ticket-status ${normalized.toLowerCase()}`}>
      {normalized}
    </span>
  );
}

function ActiveTicketCard({ ticket }) {
  const status = ticket.ticketStatus?.toUpperCase();
  const isCalled = status === "CALLED";

  const waitingAhead = ticket.queue?.waitingAhead ?? 0;
  const currentTicketNumber = ticket.queue?.currentTicketNumber;

  return (
    <article className={`active-ticket-card ${isCalled ? "called" : ""}`}>
      <div className="active-ticket-card-header">
        <div>
          <span className="ticket-label">YOUR TICKET</span>
          <h2>{ticket.ticketNumber}</h2>
        </div>

        <StatusBadge status={status} />
      </div>

      {isCalled && (
        <div className="ticket-called-alert">
          <strong>Your ticket has been called.</strong>
          <p>Please proceed to your assigned counter.</p>
        </div>
      )}

      <div className="active-ticket-service">
        <div>
          <span>Service</span>
          <strong>{ticket.service?.serviceName || "—"}</strong>
        </div>

        <div>
          <span>Branch</span>
          <strong>{ticket.branch?.branchName || "—"}</strong>
        </div>

        <div>
          <span>Counter</span>
          <strong>
            {ticket.counter?.counterName || "Not assigned"}
          </strong>
        </div>

        <div>
          <span>Join method</span>
          <strong>{ticket.joinMethod || "—"}</strong>
        </div>
      </div>

      <div className="ticket-queue-progress">
        {isCalled ? (
          <>
            <span className="queue-progress-label">
              Current ticket
            </span>
            <strong className="current-ticket-number">
              {currentTicketNumber || ticket.ticketNumber}
            </strong>
            <p>Your turn has arrived.</p>
          </>
        ) : (
          <>
            <span className="queue-progress-label">
              Customers ahead of you
            </span>
            <strong className="waiting-number">
              {waitingAhead}
            </strong>
            <p>
              {waitingAhead === 0
                ? "You are next in the queue."
                : `There ${waitingAhead === 1 ? "is" : "are"} ${waitingAhead} ${
                    waitingAhead === 1 ? "customer" : "customers"
                  } ahead of you.`}
            </p>
          </>
        )}
      </div>

      <div className="ticket-details">
        <div>
          <span>Queue position</span>
          <strong>{ticket.queuePosition ?? "—"}</strong>
        </div>

        <div>
          <span>Joined</span>
          <strong>{formatDate(ticket.createdAt)}</strong>
        </div>

        <div>
          <span>Queue status</span>
          <strong>{ticket.queue?.queueStatus || "—"}</strong>
        </div>
      </div>
    </article>
  );
}

export default function CustomerActiveTicket() {
  const [tickets, setTickets] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [lastUpdated, setLastUpdated] = useState(null);
  const [connectionStatus, setConnectionStatus] = useState("CONNECTING");

  const loadTickets = useCallback(async () => {
    try {
      setError("");

      const response = await customerTicketService.getMyTickets();

      const allTickets = Array.isArray(response)
        ? response
        : response?.tickets || [];

      const activeTickets = allTickets
        .filter((ticket) =>
          ["WAITING", "CALLED"].includes(
            ticket.ticketStatus?.toUpperCase()
          )
        )
        .sort((a, b) => {
          if (a.ticketStatus === "CALLED") return -1;
          if (b.ticketStatus === "CALLED") return 1;

          return new Date(a.createdAt) - new Date(b.createdAt);
        });

      setTickets(activeTickets);
      setLastUpdated(new Date());
    } catch (err) {
      setError(
        err.response?.data?.message ||
          "Unable to retrieve your active tickets."
      );
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    let mounted = true;
    let connection;

    async function initialize() {
      await loadTickets();

      if (!mounted) return;

      try {
        connection = createQueueHubConnection();

        // Register the listener before starting the connection.
        connection.on("CustomerTicketUpdated", async (notification) => {
          console.log("Customer ticket notification:", notification);

          if (mounted) {
            await loadTickets();
          }
        });

        connection.onreconnected(async () => {
          if (mounted) {
            setConnectionStatus("CONNECTED");
            await loadTickets();
          }
        });

        connection.onclose(() => {
          if (mounted) {
            setConnectionStatus("DISCONNECTED");
          }
        });

        await connection.start();

        if (mounted) {
          setConnectionStatus("CONNECTED");
          await loadTickets();
        }
      } catch (err) {
        console.error("Customer SignalR connection failed:", err);

        if (mounted) {
          setConnectionStatus("DISCONNECTED");
        }
      }
    }

    initialize();

    return () => {
      mounted = false;

      if (connection) {
        connection.off("CustomerTicketUpdated");
        connection.stop().catch((err) => {
          console.error("SignalR cleanup failed:", err);
        });
      }
    };
  }, [loadTickets]);

  if (loading) {
    return (
      <div className="customer-active-ticket">
        <div className="active-ticket-state">
          Loading your active tickets...
        </div>
      </div>
    );
  }

  return (
    <div className="customer-active-ticket">
      <div className="active-ticket-page-header">
        <div>
          <h1>My Active Tickets</h1>
          <p>Monitor your position and follow your queue progress.</p>
        </div>

        <button
          className="active-ticket-refresh"
          onClick={loadTickets}
        >
          Refresh
        </button>
      </div>

      <div className="active-ticket-live-status">
        <span
          className={`connection-indicator ${connectionStatus.toLowerCase()}`}
        />
        Live updates: {connectionStatus}
        {lastUpdated && (
          <span> · Updated {lastUpdated.toLocaleTimeString()}</span>
        )}
      </div>

      {error && (
        <div className="active-ticket-error">
          {error}
          <button onClick={loadTickets}>Try again</button>
        </div>
      )}

      {tickets.length === 0 && !error ? (
        <div className="active-ticket-empty">
          <div className="active-ticket-empty-icon">✓</div>
          <h2>No active tickets</h2>
          <p>
            You currently have no waiting or called tickets.
            Find a service to join a queue.
          </p>

          <a href="/customer/find-service">
            Find a service
          </a>
        </div>
      ) : (
        <div className="active-ticket-list">
          {tickets.map((ticket) => (
            <ActiveTicketCard
              key={ticket.ticketId}
              ticket={ticket}
            />
          ))}
        </div>
      )}
    </div>
  );
}
