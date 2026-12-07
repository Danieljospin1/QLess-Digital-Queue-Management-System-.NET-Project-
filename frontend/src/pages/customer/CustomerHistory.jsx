
import { useEffect, useMemo, useState } from "react";
import customerTicketService from "../../services/customer/customerTicketService";
import "./CustomerHistory.css";

const FILTERS = ["ALL", "SERVED", "CANCELLED", "SKIPPED"];

function formatDate(date) {
  if (!date) return "—";

  return new Date(date).toLocaleString([], {
    year: "numeric",
    month: "short",
    day: "numeric",
    hour: "2-digit",
    minute: "2-digit",
  });
}

function formatStatus(status) {
  if (!status) return "UNKNOWN";

  return status.charAt(0) + status.slice(1).toLowerCase();
}

export default function CustomerHistory() {
  const [tickets, setTickets] = useState([]);
  const [filter, setFilter] = useState("ALL");
  const [search, setSearch] = useState("");
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");

  useEffect(() => {
    let isMounted = true;

    async function loadHistory() {
      try {
        setLoading(true);
        setError("");

        const response = await customerTicketService.getMyTickets();

        if (!isMounted) return;

        const allTickets = Array.isArray(response)
          ? response
          : response?.tickets || [];

        // Active tickets belong on the dashboard, not in history.
        const historicalTickets = allTickets.filter((ticket) =>
          ["SERVED", "CANCELLED", "SKIPPED"].includes(
            ticket.ticketStatus?.toUpperCase()
          )
        );

        historicalTickets.sort(
          (a, b) =>
            new Date(b.completedAt || b.createdAt) -
            new Date(a.completedAt || a.createdAt)
        );

        setTickets(historicalTickets);
      } catch (err) {
        if (!isMounted) return;

        setError(
          err.response?.data?.message ||
            "Unable to load your ticket history. Please try again."
        );
      } finally {
        if (isMounted) setLoading(false);
      }
    }

    loadHistory();

    return () => {
      isMounted = false;
    };
  }, []);

  const filteredTickets = useMemo(() => {
    return tickets.filter((ticket) => {
      const status = ticket.ticketStatus?.toUpperCase();

      const matchesStatus =
        filter === "ALL" || status === filter;

      const searchTerm = search.trim().toLowerCase();

      const matchesSearch =
        !searchTerm ||
        ticket.ticketNumber?.toLowerCase().includes(searchTerm) ||
        ticket.service?.serviceName?.toLowerCase().includes(searchTerm) ||
        ticket.branch?.branchName?.toLowerCase().includes(searchTerm);

      return matchesStatus && matchesSearch;
    });
  }, [tickets, filter, search]);

  const servedCount = tickets.filter(
    (ticket) => ticket.ticketStatus?.toUpperCase() === "SERVED"
  ).length;

  const cancelledCount = tickets.filter(
    (ticket) => ticket.ticketStatus?.toUpperCase() === "CANCELLED"
  ).length;

  const skippedCount = tickets.filter(
    (ticket) => ticket.ticketStatus?.toUpperCase() === "SKIPPED"
  ).length;

  return (
    <div className="customer-history">
      <div className="history-header">
        <div>
          <h1>Ticket History</h1>
          <p>Review your previous queue visits and tickets.</p>
        </div>

        <button
          className="history-refresh"
          onClick={() => window.location.reload()}
          disabled={loading}
        >
          Refresh
        </button>
      </div>

      <div className="history-stats">
        <div className="history-stat-card">
          <span>Total historical tickets</span>
          <strong>{tickets.length}</strong>
        </div>

        <div className="history-stat-card">
          <span>Served</span>
          <strong>{servedCount}</strong>
        </div>

        <div className="history-stat-card">
          <span>Cancelled</span>
          <strong>{cancelledCount}</strong>
        </div>

        <div className="history-stat-card">
          <span>Skipped</span>
          <strong>{skippedCount}</strong>
        </div>
      </div>

      <div className="history-toolbar">
        <div className="history-filters">
          {FILTERS.map((item) => (
            <button
              key={item}
              className={filter === item ? "active" : ""}
              onClick={() => setFilter(item)}
            >
              {item === "ALL"
                ? "All tickets"
                : formatStatus(item)}
            </button>
          ))}
        </div>

        <input
          type="search"
          placeholder="Search ticket, service or branch..."
          value={search}
          onChange={(e) => setSearch(e.target.value)}
        />
      </div>

      {loading ? (
        <div className="history-state">
          <div className="history-spinner" />
          <p>Loading ticket history...</p>
        </div>
      ) : error ? (
        <div className="history-state history-error">
          <p>{error}</p>
          <button onClick={() => window.location.reload()}>
            Try again
          </button>
        </div>
      ) : filteredTickets.length === 0 ? (
        <div className="history-empty">
          <div className="history-empty-icon">↗</div>
          <h3>No tickets found</h3>
          <p>
            {tickets.length === 0
              ? "Your completed and cancelled tickets will appear here."
              : "No tickets match your current search or filter."}
          </p>
        </div>
      ) : (
        <div className="history-table-wrapper">
          <table className="history-table">
            <thead>
              <tr>
                <th>Ticket</th>
                <th>Service</th>
                <th>Branch</th>
                <th>Counter</th>
                <th>Join method</th>
                <th>Status</th>
                <th>Date</th>
              </tr>
            </thead>

            <tbody>
              {filteredTickets.map((ticket) => {
                const status = ticket.ticketStatus?.toUpperCase();

                return (
                  <tr key={ticket.ticketId}>
                    <td>
                      <strong>{ticket.ticketNumber}</strong>
                    </td>

                    <td>{ticket.service?.serviceName || "—"}</td>

                    <td>{ticket.branch?.branchName || "—"}</td>

                    <td>
                      {ticket.counter?.counterName || "—"}
                    </td>

                    <td>
                      <span className="join-method">
                        {ticket.joinMethod || "—"}
                      </span>
                    </td>

                    <td>
                      <span
                        className={`history-status ${status?.toLowerCase()}`}
                      >
                        {formatStatus(status)}
                      </span>
                    </td>

                    <td>
                      {formatDate(
                        ticket.completedAt || ticket.createdAt
                      )}
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      )}

      {!loading && !error && (
        <div className="history-footer">
          Showing {filteredTickets.length} of {tickets.length} historical tickets
        </div>
      )}
    </div>
  );
}
