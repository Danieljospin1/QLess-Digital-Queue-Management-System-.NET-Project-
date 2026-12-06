import { useCallback, useEffect, useState } from "react";
import { useAuth } from "../../context/AuthContext";
import employeeService from "../../services/employeeService";
import "./EmployeeDashboard.css";

function StatCard({ label, value, description }) {
  return (
    <div className="employee-stat-card">
      <span>{label}</span>
      <strong>{value ?? 0}</strong>
      <small>{description}</small>
    </div>
  );
}

function getQueueStatus(queue) {
  if (!queue?.hasQueueToday) return "NOT STARTED";

  return queue.queueStatus ?? "UNKNOWN";
}

export default function EmployeeDashboard() {
  const { user } = useAuth();

  const [dashboard, setDashboard] = useState(null);
  const [queue, setQueue] = useState(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");

  const loadDashboard = useCallback(async () => {
    setLoading(true);
    setError("");

    try {
      const [dashboardResult, queueResult] = await Promise.allSettled([
        employeeService.getDashboard(),
        employeeService.getCurrentQueue(),
      ]);

      if (dashboardResult.status === "rejected") {
        throw dashboardResult.reason;
      }

      setDashboard(dashboardResult.value);

      if (queueResult.status === "fulfilled") {
        setQueue(queueResult.value?.queue ?? null);
      } else {
        setQueue(null);
        console.error("Could not retrieve employee queue:", queueResult.reason);
      }
    } catch (err) {
      setError(
        err.response?.data?.message ??
        "Unable to load your dashboard. Please try again."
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
      <div className="employee-loading">
        Loading employee dashboard...
      </div>
    );
  }

  if (error) {
    return (
      <div className="employee-error">
        <p>{error}</p>
        <button onClick={loadDashboard}>Try again</button>
      </div>
    );
  }

  const employeeName =
    dashboard?.fullName ??
    user?.fullName ??
    "Employee";

  const queueStatus = getQueueStatus(queue);

  return (
    <div className="employee-dashboard">
      <div className="employee-page-heading">
        <div>
          <span className="employee-eyebrow">EMPLOYEE WORKSPACE</span>
          <h1>Dashboard</h1>
          <p>Overview of your assigned counter and today's queue.</p>
        </div>

        <button
          className="employee-refresh-button"
          onClick={loadDashboard}
        >
          Refresh
        </button>
      </div>

      <section className="employee-welcome-card">
        <div>
          <span>WELCOME BACK</span>
          <h2>{employeeName}</h2>
          <p>
            Here is the current overview of your work.
          </p>
        </div>

        <div className="employee-role-label">
          EMPLOYEE
        </div>
      </section>

      <section className="employee-section">
        <div className="employee-section-heading">
          <h2>My assignment</h2>
          <span>Assigned by your administrator</span>
        </div>

        <div className="employee-assignment-grid">
          <div className="employee-assignment-card">
            <span>Branch</span>
            <strong>{dashboard?.branchName ?? "Not assigned"}</strong>
          </div>

          <div className="employee-assignment-card">
            <span>Counter</span>
            <strong>{dashboard?.counterName ?? "Not assigned"}</strong>
            {dashboard?.counterNumber != null && (
              <small>Counter {dashboard.counterNumber}</small>
            )}
          </div>

          <div className="employee-assignment-card">
            <span>Service</span>
            <strong>{dashboard?.serviceName ?? "Not assigned"}</strong>
          </div>
        </div>
      </section>

      <section className="employee-section">
        <div className="employee-section-heading">
          <h2>Today's queue</h2>

          <span className={`employee-queue-status ${queueStatus.toLowerCase().replaceAll(" ", "-")}`}>
            {queueStatus}
          </span>
        </div>

        {!queue?.hasQueueToday && (
          <div className="employee-no-queue">
            <strong>No queue has been started today.</strong>
            <p>
              Open My Queue when you are ready to start serving customers.
            </p>
          </div>
        )}

        <div className="employee-stats-grid">
          <StatCard
            label="Total tickets"
            value={queue?.totalTickets}
            description="Tickets created today"
          />

          <StatCard
            label="Waiting"
            value={queue?.waitingTickets}
            description="Customers waiting"
          />

          <StatCard
            label="Called"
            value={queue?.calledTickets}
            description="Currently called"
          />

          <StatCard
            label="Completed"
            value={queue?.completedTickets}
            description="Customers served"
          />

          <StatCard
            label="Skipped"
            value={queue?.skippedTickets}
            description="Skipped tickets"
          />

          <StatCard
            label="Cancelled"
            value={queue?.cancelledTickets}
            description="Cancelled tickets"
          />
        </div>
      </section>
    </div>
  );
}