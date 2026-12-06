
import { useCallback, useEffect, useState } from "react";
import adminDashboardService from "../../services/admin/adminDashboardService";
import "./AdminDashboard.css";
import EmployeeServiceAssignments from "./EmployeeServiceAssignments";
function MetricCard({ label, value, description, icon, accent }) {
  return (
    <article className="admin-metric-card">
      <div className="admin-metric-top">
        <span className={`admin-metric-icon ${accent}`}>
          {icon}
        </span>
      </div>

      <p className="admin-metric-label">{label}</p>
      <h2 className="admin-metric-value">
        {Number(value ?? 0).toLocaleString()}
      </h2>
      <p className="admin-metric-description">{description}</p>
    </article>
  );
}

function getQueueStatusClass(status) {
  switch (String(status || "").toUpperCase()) {
    case "OPEN":
      return "status-open";
    case "PAUSED":
      return "status-paused";
    case "CLOSED":
      return "status-closed";
    case "NOT_STARTED":
    default:
      return "status-not-started";
  }
}

function formatQueueStatus(status) {
  const normalized = String(status || "NOT_STARTED").toUpperCase();

  return normalized
    .replaceAll("_", " ")
    .toLowerCase()
    .replace(/\b\w/g, (character) => character.toUpperCase());
}

function AdminDashboard() {
  const [dashboard, setDashboard] = useState(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");

  const loadDashboard = useCallback(async () => {
    try {
      setLoading(true);
      setError("");

      const data = await adminDashboardService.getOverview();
      setDashboard(data);
    } catch (err) {
      console.error("Failed to load admin dashboard:", err);

      setError(
        err.response?.data?.message ||
        "Unable to load dashboard information. Please try again."
      );
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    loadDashboard();
  }, [loadDashboard]);

  if (loading) {
    return (
      <div className="admin-dashboard-state">
        <div className="admin-loading-spinner" />
        <p>Loading dashboard...</p>
      </div>
    );
  }

  if (error) {
    return (
      <div className="admin-dashboard-state">
        <div className="admin-error-icon">!</div>
        <h2>Dashboard unavailable</h2>
        <p>{error}</p>

        <button
          type="button"
          className="admin-retry-button"
          onClick={loadDashboard}
        >
          Try again
        </button>
      </div>
    );
  }

  if (!dashboard) {
    return (
      <div className="admin-dashboard-state">
        <p>No dashboard information is available.</p>
        <button
          type="button"
          className="admin-retry-button"
          onClick={loadDashboard}
        >
          Refresh
        </button>
      </div>
    );
  }

  const organization = dashboard.organization ?? {};
  const summary = dashboard.summary ?? {};
  const services = dashboard.services ?? [];

  return (
    <div className="admin-dashboard">
      <header className="admin-dashboard-header">
        <div>
          <p className="admin-dashboard-eyebrow">
            ORGANIZATION OVERVIEW
          </p>

          <h1>Dashboard</h1>

          <p className="admin-dashboard-subtitle">
            Welcome to {organization.organizationName || "your organization"}.
            Here is an overview of today's queue operations.
          </p>
        </div>

        <button
          type="button"
          className="admin-refresh-button"
          onClick={loadDashboard}
        >
          <span>↻</span>
          Refresh
        </button>
      </header>

      <section className="admin-metrics-grid">
        <MetricCard
          label="Total tickets today"
          value={summary.totalTicketsToday}
          description="Tickets created today"
          icon="▤"
          accent="blue"
        />

        <MetricCard
          label="Waiting customers"
          value={summary.waitingCustomers}
          description="Customers waiting in queues"
          icon="◷"
          accent="orange"
        />

        <MetricCard
          label="Currently serving"
          value={summary.currentlyServing}
          description="Tickets currently called"
          icon="⇢"
          accent="purple"
        />

        <MetricCard
          label="Completed today"
          value={summary.completedToday}
          description="Successfully completed tickets"
          icon="✓"
          accent="green"
        />

        <MetricCard
          label="Total employees"
          value={summary.totalEmployees}
          description="Registered employees"
          icon="♙"
          accent="blue"
        />

        <MetricCard
          label="Active services"
          value={summary.activeServices}
          description={`${summary.totalServices ?? 0} services registered`}
          icon="☷"
          accent="teal"
        />
      </section>

      <section className="admin-dashboard-secondary-grid">
        <article className="admin-dashboard-panel">
          <div className="admin-panel-header">
            <div>
              <h2>Ticket sources</h2>
              <p>How customers joined queues today</p>
            </div>
          </div>

          <div className="admin-ticket-source-list">
            <div className="admin-ticket-source">
              <div className="admin-source-label">
                <span className="admin-source-dot remote-dot" />
                <span>Remote</span>
              </div>
              <strong>
                {Number(summary.remoteTicketsToday ?? 0).toLocaleString()}
              </strong>
            </div>

            <div className="admin-ticket-source">
              <div className="admin-source-label">
                <span className="admin-source-dot onsite-dot" />
                <span>Onsite</span>
              </div>
              <strong>
                {Number(summary.onsiteTicketsToday ?? 0).toLocaleString()}
              </strong>
            </div>
          </div>

          <div className="admin-source-total">
            <span>Total tickets today</span>
            <strong>
              {Number(summary.totalTicketsToday ?? 0).toLocaleString()}
            </strong>
          </div>
        </article>

        <article className="admin-dashboard-panel">
          <div className="admin-panel-header">
            <div>
              <h2>Today's ticket outcomes</h2>
              <p>Completed and cancelled tickets</p>
            </div>
          </div>

          <div className="admin-outcome-list">
            <div className="admin-outcome-item">
              <span>Completed</span>
              <strong className="outcome-completed">
                {Number(summary.completedToday ?? 0).toLocaleString()}
              </strong>
            </div>

            <div className="admin-outcome-item">
              <span>Cancelled</span>
              <strong className="outcome-cancelled">
                {Number(summary.cancelledToday ?? 0).toLocaleString()}
              </strong>
            </div>
          </div>
        </article>
      </section>

      <section className="admin-dashboard-panel admin-services-panel">
        <div className="admin-panel-header">
          <div>
            <h2>Service queue overview</h2>
            <p>Queue activity for each organization service</p>
          </div>

          <span className="admin-service-count">
            {services.length} {services.length === 1 ? "service" : "services"}
          </span>
        </div>

        {services.length === 0 ? (
          <div className="admin-empty-services">
            <span>☷</span>
            <h3>No services found</h3>
            <p>
              Services created for your organization will appear here.
            </p>
          </div>
        ) : (
          <div className="admin-table-wrapper">
            <table className="admin-services-table">
              <thead>
                <tr>
                  <th>Service</th>
                  <th>Availability</th>
                  <th>Queue status</th>
                  <th>Waiting</th>
                  <th>Serving</th>
                  <th>Completed</th>
                </tr>
              </thead>

              <tbody>
                {services.map((service) => (
                  <tr key={service.serviceId}>
                    <td>
                      <strong>{service.serviceName}</strong>
                    </td>

                    <td>
                      <span
                        className={`admin-availability ${
                          service.isActive
                            ? "availability-active"
                            : "availability-inactive"
                        }`}
                      >
                        {service.isActive ? "Active" : "Inactive"}
                      </span>
                    </td>

                    <td>
                      <span
                        className={`admin-queue-status ${getQueueStatusClass(
                          service.queueStatus
                        )}`}
                      >
                        {formatQueueStatus(service.queueStatus)}
                      </span>
                    </td>

                    <td>{service.waitingCount ?? 0}</td>
                    <td>{service.servingCount ?? 0}</td>
                    <td>{service.completedCount ?? 0}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>
       <EmployeeServiceAssignments />
    </div>
  );
}

export default AdminDashboard;
