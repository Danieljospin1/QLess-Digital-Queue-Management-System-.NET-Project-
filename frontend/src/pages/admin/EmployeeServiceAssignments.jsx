
import { useCallback, useEffect, useMemo, useState } from "react";
import employeeServiceAssignmentService from "../../services/admin/employeeServiceAssignmentService";
import "./EmployeeServiceAssignments.css";

function read(object, camelCase, pascalCase) {
  return object?.[camelCase] ?? object?.[pascalCase];
}

function getErrorMessage(error, fallback) {
  return (
    error.response?.data?.message ||
    error.response?.data?.title ||
    fallback
  );
}

function EmployeeServiceAssignments() {
  const [employees, setEmployees] = useState([]);
  const [services, setServices] = useState([]);
  const [assignments, setAssignments] = useState([]);

  const [selectedEmployeeId, setSelectedEmployeeId] = useState("");
  const [selectedServiceId, setSelectedServiceId] = useState("");

  const [loading, setLoading] = useState(true);
  const [loadingAssignments, setLoadingAssignments] = useState(false);
  const [saving, setSaving] = useState(false);

  const [error, setError] = useState("");
  const [success, setSuccess] = useState("");

  const loadInitialData = useCallback(async () => {
    try {
      setLoading(true);
      setError("");

      const [employeeData, serviceData] = await Promise.all([
        employeeServiceAssignmentService.getEmployees(),
        employeeServiceAssignmentService.getServices(),
      ]);

      setEmployees(Array.isArray(employeeData) ? employeeData : []);
      setServices(Array.isArray(serviceData) ? serviceData : []);
    } catch (err) {
      console.error("Failed to load assignment data:", err);
      setError(
        getErrorMessage(err, "Unable to load employees and services.")
      );
    } finally {
      setLoading(false);
    }
  }, []);

  const loadAssignments = useCallback(async (employeeId) => {
    if (!employeeId) {
      setAssignments([]);
      return;
    }

    try {
      setLoadingAssignments(true);
      setError("");
      setSuccess("");

      const data =
        await employeeServiceAssignmentService.getEmployeeServices(
          employeeId
        );

      setAssignments(Array.isArray(data) ? data : []);
    } catch (err) {
      console.error("Failed to load employee services:", err);
      setAssignments([]);
      setError(
        getErrorMessage(err, "Unable to load this employee's services.")
      );
    } finally {
      setLoadingAssignments(false);
    }
  }, []);

  useEffect(() => {
    loadInitialData();
  }, [loadInitialData]);

  useEffect(() => {
    loadAssignments(selectedEmployeeId);
  }, [selectedEmployeeId, loadAssignments]);

  const selectedEmployee = useMemo(
    () =>
      employees.find(
        (employee) =>
          String(read(employee, "userId", "UserId")) ===
          String(selectedEmployeeId)
      ),
    [employees, selectedEmployeeId]
  );

  const activeEmployees = useMemo(
    () =>
      employees.filter(
        (employee) =>
          read(employee, "isActive", "IsActive") === true
      ),
    [employees]
  );

  const activeServices = useMemo(
    () =>
      services.filter(
        (service) =>
          read(service, "isActive", "IsActive") === true
      ),
    [services]
  );

  const assignedServiceIds = useMemo(
    () =>
      new Set(
        assignments.map((assignment) =>
          String(read(assignment, "serviceId", "ServiceId"))
        )
      ),
    [assignments]
  );

  const availableServices = useMemo(
    () =>
      activeServices.filter(
        (service) =>
          !assignedServiceIds.has(
            String(read(service, "serviceId", "ServiceId"))
          )
      ),
    [activeServices, assignedServiceIds]
  );

  async function handleAssignService(event) {
    event.preventDefault();

    if (!selectedEmployeeId || !selectedServiceId) {
      setError("Select an employee and a service.");
      return;
    }

    try {
      setSaving(true);
      setError("");
      setSuccess("");

      await employeeServiceAssignmentService.assignService(
        selectedEmployeeId,
        Number(selectedServiceId)
      );

      setSelectedServiceId("");
      setSuccess("Service assigned successfully.");

      await loadAssignments(selectedEmployeeId);
    } catch (err) {
      console.error("Failed to assign service:", err);
      setError(
        getErrorMessage(err, "Unable to assign this service.")
      );
    } finally {
      setSaving(false);
    }
  }

  async function handleRemoveService(serviceId, serviceName) {
    const confirmed = window.confirm(
      `Remove "${serviceName}" from this employee?`
    );

    if (!confirmed) return;

    try {
      setSaving(true);
      setError("");
      setSuccess("");

      await employeeServiceAssignmentService.removeService(
        selectedEmployeeId,
        serviceId
      );

      setSuccess("Service assignment removed successfully.");

      await loadAssignments(selectedEmployeeId);
    } catch (err) {
      console.error("Failed to remove service assignment:", err);
      setError(
        getErrorMessage(
          err,
          "Unable to remove this assignment. The employee may still be assigned to a counter for this service."
        )
      );
    } finally {
      setSaving(false);
    }
  }

  if (loading) {
    return (
      <section className="employee-assignment-panel">
        <div className="assignment-loading">
          <div className="admin-loading-spinner" />
          <p>Loading employee assignment data...</p>
        </div>
      </section>
    );
  }

  return (
    <section className="admin-dashboard-panel employee-assignment-panel">
      <div className="admin-panel-header assignment-header">
        <div>
          <h2>Employee Service Assignments</h2>
          <p>
            Manage the services each employee is authorized to handle.
          </p>
        </div>

        <button
          type="button"
          className="assignment-refresh-button"
          onClick={loadInitialData}
          disabled={saving || loadingAssignments}
        >
          Refresh data
        </button>
      </div>

      {error && (
        <div className="assignment-message assignment-error">
          {error}
        </div>
      )}

      {success && (
        <div className="assignment-message assignment-success">
          {success}
        </div>
      )}

      <div className="assignment-employee-selector">
        <label htmlFor="assignmentEmployee">
          Select employee
        </label>

        <select
          id="assignmentEmployee"
          value={selectedEmployeeId}
          onChange={(event) => {
            setSelectedEmployeeId(event.target.value);
            setSelectedServiceId("");
            setError("");
            setSuccess("");
          }}
        >
          <option value="">Choose an employee</option>

          {activeEmployees.map((employee) => {
            const userId = read(employee, "userId", "UserId");
            const fullName = read(employee, "fullName", "FullName");
            const branchName = read(employee, "branchName", "BranchName");

            return (
              <option key={userId} value={userId}>
                {fullName} {branchName ? `— ${branchName}` : ""}
              </option>
            );
          })}
        </select>

        {activeEmployees.length === 0 && (
          <p className="assignment-hint">
            No active employees are available. Create or activate an
            employee first.
          </p>
        )}
      </div>

      {selectedEmployee && (
        <>
          <div className="assignment-employee-info">
            <div>
              <span className="assignment-info-label">Employee</span>
              <strong>
                {read(selectedEmployee, "fullName", "FullName")}
              </strong>
            </div>

            <div>
              <span className="assignment-info-label">Branch</span>
              <strong>
                {read(selectedEmployee, "branchName", "BranchName") ||
                  "Not assigned"}
              </strong>
            </div>

            <div>
              <span className="assignment-info-label">Assigned services</span>
              <strong>{assignments.length}</strong>
            </div>
          </div>

          <div className="assignment-add-section">
            <h3>Assign a service</h3>

            <form
              className="assignment-add-form"
              onSubmit={handleAssignService}
            >
              <select
                value={selectedServiceId}
                onChange={(event) =>
                  setSelectedServiceId(event.target.value)
                }
                disabled={
                  saving ||
                  loadingAssignments ||
                  availableServices.length === 0
                }
              >
                <option value="">Choose a service</option>

                {availableServices.map((service) => {
                  const serviceId = read(
                    service,
                    "serviceId",
                    "ServiceId"
                  );

                  return (
                    <option key={serviceId} value={serviceId}>
                      {read(service, "serviceName", "ServiceName")}
                    </option>
                  );
                })}
              </select>

              <button
                type="submit"
                disabled={
                  saving ||
                  loadingAssignments ||
                  !selectedServiceId
                }
              >
                {saving ? "Saving..." : "Assign service"}
              </button>
            </form>

            {availableServices.length === 0 && (
              <p className="assignment-hint">
                No additional active services are available to assign.
              </p>
            )}
          </div>

          <div className="assignment-list-section">
            <div className="assignment-list-heading">
              <h3>Currently assigned services</h3>
              <span>{assignments.length} assigned</span>
            </div>

            {loadingAssignments ? (
              <p className="assignment-empty">
                Loading assignments...
              </p>
            ) : assignments.length === 0 ? (
              <div className="assignment-empty">
                <h4>No services assigned</h4>
                <p>
                  Select a service above to authorize this employee to
                  handle it.
                </p>
              </div>
            ) : (
              <div className="assignment-list">
                {assignments.map((assignment) => {
                  const serviceId = read(
                    assignment,
                    "serviceId",
                    "ServiceId"
                  );
                  const serviceName = read(
                    assignment,
                    "serviceName",
                    "ServiceName"
                  );
                  const isActive = read(
                    assignment,
                    "isActive",
                    "IsActive"
                  );

                  return (
                    <article
                      className="assignment-service-item"
                      key={read(
                        assignment,
                        "employeeServiceId",
                        "EmployeeServiceId"
                      )}
                    >
                      <div className="assignment-service-details">
                        <strong>{serviceName}</strong>
                        <span>
                          {read(
                            assignment,
                            "estimatedDuration",
                            "EstimatedDuration"
                          )}{" "}
                          estimated duration
                        </span>
                      </div>

                      <div className="assignment-service-actions">
                        <span
                          className={`assignment-service-status ${
                            isActive
                              ? "assignment-active"
                              : "assignment-inactive"
                          }`}
                        >
                          {isActive ? "Active" : "Inactive"}
                        </span>

                        <button
                          type="button"
                          className="assignment-remove-button"
                          disabled={saving}
                          onClick={() =>
                            handleRemoveService(serviceId, serviceName)
                          }
                        >
                          Remove
                        </button>
                      </div>
                    </article>
                  );
                })}
              </div>
            )}
          </div>
        </>
      )}

      {!selectedEmployeeId && (
        <div className="assignment-empty assignment-select-prompt">
          <h3>Select an employee</h3>
          <p>
            Choose an employee above to view and manage their service
            assignments.
          </p>
        </div>
      )}
    </section>
  );
}

export default EmployeeServiceAssignments;
