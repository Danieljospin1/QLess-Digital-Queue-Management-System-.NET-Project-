
import { useCallback, useEffect, useState } from "react";
import { Link } from "react-router-dom";
import {
  ArrowRight,
  Clock3,
  History,
  MapPin,
  RefreshCw,
  Ticket,
  Users,
} from "lucide-react";

import { useAuth } from "../../context/AuthContext";
import customerTicketService from "../../services/customer/customerTicketService";
import "./CustomerDashboard.css";

function formatDate(dateValue) {
  if (!dateValue) return "Date unavailable";

  const date = new Date(dateValue);

  if (Number.isNaN(date.getTime())) {
    return "Date unavailable";
  }

  return date.toLocaleString([], {
    dateStyle: "medium",
    timeStyle: "short",
  });
}

function getStatusLabel(status) {
  switch (status?.toUpperCase()) {
    case "WAITING":
      return "Waiting";
    case "CALLED":
      return "Called";
    default:
      return status || "Unknown";
  }
}

function TicketCard({ ticket }) {
  const isCalled = ticket.ticketStatus?.toUpperCase() === "CALLED";

  return (
    <article className="customer-ticket-card">
      <div className="customer-ticket-top">
        <div>
          <span className="customer-ticket-label">YOUR TICKET</span>
          <h3>{ticket.ticketNumber}</h3>
        </div>

        <span
          className={`customer-ticket-status ${
            isCalled ? "status-called" : "status-waiting"
          }`}
        >
          {getStatusLabel(ticket.ticketStatus)}
        </span>
      </div>

      <div className="customer-ticket-service">
        <strong>{ticket.service?.serviceName || "Service"}</strong>
        <span>
          <MapPin size={14} />
          {ticket.branch?.branchName || "Branch unavailable"}
        </span>
      </div>

      <div className="customer-ticket-divider" />

      {isCalled ? (
        <div className="customer-called-message">
          <div className="customer-called-icon">
            <Ticket size={20} />
          </div>

          <div>
            <strong>Your ticket has been called</strong>
            <p>
              Please proceed to counter{" "}
              {ticket.counter?.counterNumber ?? "assigned to you"}.
            </p>
          </div>
        </div>
      ) : (
        <div className="customer-ticket-stats">
          <div className="customer-ticket-stat">
            <Users size={19} />
            <div>
              <strong>{ticket.queue?.waitingAhead ?? 0}</strong>
              <span>People ahead</span>
            </div>
          </div>

          <div className="customer-ticket-stat">
            <Clock3 size={19} />
            <div>
              <strong>
                {ticket.queue?.currentTicketNumber || "—"}
              </strong>
              <span>Currently called</span>
            </div>
          </div>
        </div>
      )}

      <div className="customer-ticket-footer">
        <span>Joined {formatDate(ticket.createdAt)}</span>

        <Link to={`/customer/ticket/${ticket.ticketId}`}>
          View ticket <ArrowRight size={15} />
        </Link>
      </div>
    </article>
  );
}

export default function CustomerDashboard() {
  const { user } = useAuth();

  const [tickets, setTickets] = useState([]);
  const [loading, setLoading] = useState(true);
  const [refreshing, setRefreshing] = useState(false);
  const [error, setError] = useState("");

  const customerName =
    user?.fullName ?? user?.FullName ?? "Customer";

  const loadTickets = useCallback(async (isRefresh = false) => {
    if (isRefresh) {
      setRefreshing(true);
    } else {
      setLoading(true);
    }

    setError("");

    try {
      const data = await customerTicketService.getMyTickets();

      setTickets(Array.isArray(data?.tickets) ? data.tickets : []);
    } catch (err) {
      console.error("Failed to load customer tickets:", err);

      setError(
        err.response?.data?.message ||
          "We couldn't load your tickets. Please try again."
      );
    } finally {
      setLoading(false);
      setRefreshing(false);
    }
  }, []);

  useEffect(() => {
    loadTickets();
  }, [loadTickets]);

  const activeTickets = tickets.filter((ticket) =>
    ["WAITING", "CALLED"].includes(
      ticket.ticketStatus?.toUpperCase()
    )
  );

  const waitingCount = activeTickets.filter(
    (ticket) => ticket.ticketStatus?.toUpperCase() === "WAITING"
  ).length;

  const calledCount = activeTickets.filter(
    (ticket) => ticket.ticketStatus?.toUpperCase() === "CALLED"
  ).length;

  return (
    <div className="customer-dashboard">
      <header className="customer-dashboard-header">
        <div>
          <span className="customer-dashboard-eyebrow">
            CUSTOMER WORKSPACE
          </span>

          <h1>Welcome, {customerName}</h1>

          <p>
            Manage your queue tickets and keep track of your place in line.
          </p>
        </div>

        <Link
          to="/customer/find-service"
          className="customer-find-service-button"
        >
          <Ticket size={18} />
          Find a Service
        </Link>
      </header>

      <section className="customer-overview">
        <div className="customer-overview-card">
          <div className="customer-overview-icon blue">
            <Ticket size={20} />
          </div>

          <div>
            <span>Active tickets</span>
            <strong>{loading ? "—" : activeTickets.length}</strong>
          </div>
        </div>

        <div className="customer-overview-card">
          <div className="customer-overview-icon amber">
            <Clock3 size={20} />
          </div>

          <div>
            <span>Waiting</span>
            <strong>{loading ? "—" : waitingCount}</strong>
          </div>
        </div>

        <div className="customer-overview-card">
          <div className="customer-overview-icon green">
            <Users size={20} />
          </div>

          <div>
            <span>Called</span>
            <strong>{loading ? "—" : calledCount}</strong>
          </div>
        </div>
      </section>

      <section className="customer-active-section">
        <div className="customer-section-header">
          <div>
            <h2>My active tickets</h2>
            <p>Follow the progress of your current queue tickets.</p>
          </div>

          <button
            type="button"
            className="customer-refresh-button"
            onClick={() => loadTickets(true)}
            disabled={loading || refreshing}
          >
            <RefreshCw
              size={16}
              className={refreshing ? "refresh-spinning" : ""}
            />
            {refreshing ? "Refreshing..." : "Refresh"}
          </button>
        </div>

        {loading ? (
          <div className="customer-dashboard-message">
            <div className="customer-loader" />
            <p>Loading your tickets...</p>
          </div>
        ) : error ? (
          <div className="customer-dashboard-error">
            <p>{error}</p>

            <button
              type="button"
              onClick={() => loadTickets()}
            >
              Try again
            </button>
          </div>
        ) : activeTickets.length === 0 ? (
          <div className="customer-empty-state">
            <div className="customer-empty-icon">
              <Ticket size={28} />
            </div>

            <h3>You don't have an active ticket</h3>

            <p>
              Find an organization, choose a branch and service, and join
              a queue when one is open.
            </p>

            <Link
              to="/customer/find-service"
              className="customer-empty-button"
            >
              Find a Service <ArrowRight size={16} />
            </Link>
          </div>
        ) : (
          <div className="customer-ticket-list">
            {activeTickets.map((ticket) => (
              <TicketCard
                key={ticket.ticketId}
                ticket={ticket}
              />
            ))}
          </div>
        )}
      </section>

      <section className="customer-history-banner">
        <div className="customer-history-icon">
          <History size={21} />
        </div>

        <div>
          <h3>Previous tickets</h3>
          <p>Review tickets you have completed or cancelled.</p>
        </div>

        <Link to="/customer/history">
          View history <ArrowRight size={16} />
        </Link>
      </section>
    </div>
  );
}
