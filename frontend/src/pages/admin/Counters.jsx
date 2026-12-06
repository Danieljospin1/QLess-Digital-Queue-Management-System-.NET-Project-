
import { useEffect, useMemo, useState } from "react";
import counterService from "../../services/admin/counterService";
import branchService from "../../services/admin/branchService";
import serviceService from "../../services/admin/serviceService";
import employeeService from "../../services/admin/employeeService";
import "./Counters.css";

const read = (obj, camel, pascal = camel) =>
  obj?.[camel] ?? obj?.[pascal];

const getErrorMessage = (error, fallback) =>
  error?.response?.data?.message || fallback;

const emptyForm = {
  counterName: "",
  counterNumber: "",
  branchId: "",
  serviceId: "",
  assignedStaffId: "",
};

export default function Counters() {
  const [counters, setCounters] = useState([]);
  const [branches, setBranches] = useState([]);
  const [services, setServices] = useState([]);
  const [employees, setEmployees] = useState([]);
  const [assignments, setAssignments] = useState([]);

  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState("");
  const [success, setSuccess] = useState("");

  const [search, setSearch] = useState("");
  const [branchFilter, setBranchFilter] = useState("ALL");
  const [statusFilter, setStatusFilter] = useState("ALL");

  const [modal, setModal] = useState(null);
  const [form, setForm] = useState(emptyForm);

  const loadData = async () => {
    setLoading(true);
    setError("");

    try {
      const [
        counterData,
        branchData,
        serviceData,
        employeeData,
        assignmentData,
      ] = await Promise.all([
        counterService.getAll(),
        branchService.getAll(),
        serviceService.getAll(),
        employeeService.getAll(),
        employeeService.getAllAssignments(),
      ]);

      setCounters(Array.isArray(counterData) ? counterData : []);
      setBranches(Array.isArray(branchData) ? branchData : []);
      setServices(Array.isArray(serviceData) ? serviceData : []);
      setEmployees(Array.isArray(employeeData) ? employeeData : []);
      setAssignments(Array.isArray(assignmentData) ? assignmentData : []);
    } catch (err) {
      setError(
        getErrorMessage(err, "Unable to load counter management data.")
      );
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    loadData();
  }, []);

  const normalizedCounters = useMemo(
    () =>
      counters.map((counter) => ({
        counterId: read(counter, "counterId", "CounterId"),
        counterName: read(counter, "counterName", "CounterName"),
        counterNumber: read(counter, "counterNumber", "CounterNumber"),
        serviceId: read(counter, "serviceId", "ServiceId"),
        serviceName: read(counter, "serviceName", "ServiceName"),
        branchId: read(counter, "branchId", "BranchId"),
        branchName: read(counter, "branchName", "BranchName"),
        assignedStaffId: read(
          counter,
          "assignedStaffId",
          "AssignedStaffId"
        ),
        assignedStaffName: read(
          counter,
          "assignedStaffName",
          "AssignedStaffName"
        ),
        isActive: read(counter, "isActive", "IsActive"),
      })),
    [counters]
  );

  const normalizedBranches = useMemo(
    () =>
      branches.map((branch) => ({
        branchId: read(branch, "branchId", "BranchId"),
        branchName: read(branch, "branchName", "BranchName"),
        isActive: read(branch, "isActive", "IsActive"),
      })),
    [branches]
  );

  const normalizedServices = useMemo(
    () =>
      services.map((service) => ({
        serviceId: read(service, "serviceId", "ServiceId"),
        serviceName: read(service, "serviceName", "ServiceName"),
        isActive: read(service, "isActive", "IsActive"),
      })),
    [services]
  );

  const normalizedEmployees = useMemo(
    () =>
      employees.map((employee) => ({
        userId: read(employee, "userId", "UserId"),
        fullName: read(employee, "fullName", "FullName"),
        branchId: read(employee, "branchId", "BranchId"),
        isActive: read(employee, "isActive", "IsActive"),
      })),
    [employees]
  );

  const activeBranches = normalizedBranches.filter(
    (branch) => branch.isActive
  );

  const activeServices = normalizedServices.filter(
    (service) => service.isActive
  );

  const eligibleEmployees = useMemo(() => {
    if (!form.branchId || !form.serviceId) return [];

    return normalizedEmployees.filter((employee) => {
      const isActive = employee.isActive === true;
      const belongsToBranch =
        Number(employee.branchId) === Number(form.branchId);

      const hasServiceAssignment = assignments.some((assignment) => {
        const employeeId = read(
          assignment,
          "employeeUserId",
          "EmployeeUserId"
        );
        const serviceId = read(assignment, "serviceId", "ServiceId");
        const branchId = read(assignment, "branchId", "BranchId");

        return (
          Number(employeeId) === Number(employee.userId) &&
          Number(serviceId) === Number(form.serviceId) &&
          Number(branchId) === Number(form.branchId)
        );
      });

      return isActive && belongsToBranch && hasServiceAssignment;
    });
  }, [
    form.branchId,
    form.serviceId,
    normalizedEmployees,
    assignments,
  ]);

  const filteredCounters = useMemo(() => {
    const term = search.trim().toLowerCase();

    return normalizedCounters.filter((counter) => {
      const matchesSearch =
        !term ||
        counter.counterName?.toLowerCase().includes(term) ||
        counter.branchName?.toLowerCase().includes(term) ||
        counter.serviceName?.toLowerCase().includes(term) ||
        String(counter.counterNumber).includes(term) ||
        counter.assignedStaffName?.toLowerCase().includes(term);

      const matchesBranch =
        branchFilter === "ALL" ||
        Number(counter.branchId) === Number(branchFilter);

      const matchesStatus =
        statusFilter === "ALL" ||
        (statusFilter === "ACTIVE" && counter.isActive) ||
        (statusFilter === "INACTIVE" && !counter.isActive);

      return matchesSearch && matchesBranch && matchesStatus;
    });
  }, [normalizedCounters, search, branchFilter, statusFilter]);

  const stats = useMemo(
    () => ({
      total: normalizedCounters.length,
      active: normalizedCounters.filter((c) => c.isActive).length,
      inactive: normalizedCounters.filter((c) => !c.isActive).length,
      assigned: normalizedCounters.filter((c) => c.assignedStaffId).length,
    }),
    [normalizedCounters]
  );

  const openCreate = () => {
    setForm(emptyForm);
    setError("");
    setModal({ type: "create" });
  };

  const openEdit = (counter) => {
    setForm({
      counterName: counter.counterName || "",
      counterNumber: String(counter.counterNumber ?? ""),
      branchId: String(counter.branchId),
      serviceId: String(counter.serviceId),
      assignedStaffId: counter.assignedStaffId
        ? String(counter.assignedStaffId)
        : "",
    });

    setError("");
    setModal({ type: "edit", counter });
  };

  const openDetails = (counter) => {
    setModal({ type: "details", counter });
  };

  const closeModal = () => {
    if (!saving) {
      setModal(null);
      setForm(emptyForm);
    }
  };

  const handleChange = (event) => {
    const { name, value } = event.target;

    setForm((previous) => {
      const updated = { ...previous, [name]: value };

      // A previous employee selection may not be valid for a new
      // branch or service.
      if (name === "branchId" || name === "serviceId") {
        updated.assignedStaffId = "";
      }

      return updated;
    });
  };

  const handleSubmit = async (event) => {
    event.preventDefault();
    setError("");
    setSuccess("");

    const counterName = form.counterName.trim();
    const counterNumber = Number(form.counterNumber);

    if (counterName.length < 2 || counterName.length > 100) {
      setError("Counter name must contain between 2 and 100 characters.");
      return;
    }

    if (!Number.isInteger(counterNumber) || counterNumber < 1) {
      setError("Enter a valid counter number.");
      return;
    }

    if (modal.type === "create" && (!form.branchId || !form.serviceId)) {
      setError("Select both a branch and a service.");
      return;
    }

    if (
      form.assignedStaffId &&
      !eligibleEmployees.some(
        (employee) =>
          Number(employee.userId) === Number(form.assignedStaffId)
      )
    ) {
      setError("The selected employee is not eligible for this counter.");
      return;
    }

    const assignedStaffId = form.assignedStaffId
      ? Number(form.assignedStaffId)
      : null;

    setSaving(true);

    try {
      if (modal.type === "create") {
        await counterService.create({
          counterName,
          counterNumber,
          branchId: Number(form.branchId),
          serviceId: Number(form.serviceId),
          assignedStaffId,
        });

        setSuccess("Counter created successfully.");
      } else {
        await counterService.update(modal.counter.counterId, {
          counterName,
          counterNumber,
          assignedStaffId,
        });

        setSuccess("Counter updated successfully.");
      }

      setModal(null);
      setForm(emptyForm);
      await loadData();
    } catch (err) {
      setError(getErrorMessage(err, "Unable to save the counter."));
    } finally {
      setSaving(false);
    }
  };

  const handleStatusChange = async (counter) => {
    const action = counter.isActive ? "deactivate" : "activate";

    if (
      !window.confirm(
        `Are you sure you want to ${action} "${counter.counterName}"?`
      )
    ) {
      return;
    }

    setError("");
    setSuccess("");

    try {
      await counterService.updateStatus(
        counter.counterId,
        !counter.isActive
      );

      setSuccess(`Counter ${action}d successfully.`);
      await loadData();
    } catch (err) {
      setError(
        getErrorMessage(err, `Unable to ${action} this counter.`)
      );
    }
  };

  const handleDelete = async (counter) => {
    const confirmed = window.confirm(
      `Permanently delete "${counter.counterName}"? This cannot be undone. If queues or tickets reference it, the server will reject the deletion.`
    );

    if (!confirmed) return;

    setError("");
    setSuccess("");

    try {
      await counterService.delete(counter.counterId);
      setSuccess("Counter deleted successfully.");
      await loadData();
    } catch (err) {
      setError(getErrorMessage(err, "Unable to delete this counter."));
    }
  };

  return (
    <div className="counters-page">
      <div className="counters-header">
        <div>
          <h1>Counters</h1>
          <p>Manage service counters and employee assignments.</p>
        </div>

        <button className="counter-primary-btn" onClick={openCreate}>
          + Add Counter
        </button>
      </div>

      {error && !modal && <div className="counter-alert error">{error}</div>}
      {success && <div className="counter-alert success">{success}</div>}

      <div className="counter-stats">
        <div className="counter-stat-card">
          <span>Total counters</span>
          <strong>{stats.total}</strong>
        </div>
        <div className="counter-stat-card">
          <span>Active</span>
          <strong>{stats.active}</strong>
        </div>
        <div className="counter-stat-card">
          <span>Inactive</span>
          <strong>{stats.inactive}</strong>
        </div>
        <div className="counter-stat-card">
          <span>Assigned employees</span>
          <strong>{stats.assigned}</strong>
        </div>
      </div>

      <div className="counter-toolbar">
        <input
          type="search"
          placeholder="Search counters, branches, services..."
          value={search}
          onChange={(event) => setSearch(event.target.value)}
        />

        <select
          value={branchFilter}
          onChange={(event) => setBranchFilter(event.target.value)}
        >
          <option value="ALL">All branches</option>
          {normalizedBranches.map((branch) => (
            <option key={branch.branchId} value={branch.branchId}>
              {branch.branchName}
            </option>
          ))}
        </select>

        <select
          value={statusFilter}
          onChange={(event) => setStatusFilter(event.target.value)}
        >
          <option value="ALL">All statuses</option>
          <option value="ACTIVE">Active</option>
          <option value="INACTIVE">Inactive</option>
        </select>
      </div>

      <div className="counter-table-container">
        {loading ? (
          <div className="counter-empty">Loading counters...</div>
        ) : filteredCounters.length === 0 ? (
          <div className="counter-empty">
            <h3>No counters found</h3>
            <p>Try changing your filters or create a new counter.</p>
          </div>
        ) : (
          <table className="counter-table">
            <thead>
              <tr>
                <th>Counter</th>
                <th>Branch</th>
                <th>Service</th>
                <th>Assigned employee</th>
                <th>Status</th>
                <th>Actions</th>
              </tr>
            </thead>

            <tbody>
              {filteredCounters.map((counter) => (
                <tr key={counter.counterId}>
                  <td>
                    <strong>{counter.counterName}</strong>
                    <small>Number {counter.counterNumber}</small>
                  </td>
                  <td>{counter.branchName}</td>
                  <td>{counter.serviceName}</td>
                  <td>
                    {counter.assignedStaffName || (
                      <span className="counter-unassigned">
                        Not assigned
                      </span>
                    )}
                  </td>
                  <td>
                    <span
                      className={`counter-status ${
                        counter.isActive ? "active" : "inactive"
                      }`}
                    >
                      {counter.isActive ? "Active" : "Inactive"}
                    </span>
                  </td>
                  <td>
                    <div className="counter-actions">
                      <button onClick={() => openDetails(counter)}>
                        View
                      </button>
                      <button onClick={() => openEdit(counter)}>
                        Edit
                      </button>
                      <button
                        onClick={() => handleStatusChange(counter)}
                      >
                        {counter.isActive ? "Deactivate" : "Activate"}
                      </button>
                      <button
                        className="danger"
                        onClick={() => handleDelete(counter)}
                      >
                        Delete
                      </button>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </div>

      {modal && (
        <div className="counter-modal-backdrop" onMouseDown={closeModal}>
          <div
            className="counter-modal"
            onMouseDown={(event) => event.stopPropagation()}
          >
            <div className="counter-modal-header">
              <div>
                <h2>
                  {modal.type === "create"
                    ? "Create counter"
                    : modal.type === "edit"
                      ? "Edit counter"
                      : "Counter details"}
                </h2>
                <p>
                  {modal.type === "details"
                    ? "Counter configuration and assignment."
                    : "Enter the counter information below."}
                </p>
              </div>

              <button
                className="counter-close-btn"
                onClick={closeModal}
                aria-label="Close"
              >
                ×
              </button>
            </div>

            {modal.type === "details" ? (
              <div className="counter-details">
                <div>
                  <span>Counter name</span>
                  <strong>{modal.counter.counterName}</strong>
                </div>
                <div>
                  <span>Counter number</span>
                  <strong>{modal.counter.counterNumber}</strong>
                </div>
                <div>
                  <span>Branch</span>
                  <strong>{modal.counter.branchName}</strong>
                </div>
                <div>
                  <span>Service</span>
                  <strong>{modal.counter.serviceName}</strong>
                </div>
                <div>
                  <span>Assigned employee</span>
                  <strong>
                    {modal.counter.assignedStaffName || "Not assigned"}
                  </strong>
                </div>
                <div>
                  <span>Status</span>
                  <strong>
                    {modal.counter.isActive ? "Active" : "Inactive"}
                  </strong>
                </div>
              </div>
            ) : (
              <form onSubmit={handleSubmit}>
                {error && (
                  <div className="counter-alert error">{error}</div>
                )}

                <label>
                  Counter name
                  <input
                    name="counterName"
                    value={form.counterName}
                    onChange={handleChange}
                    placeholder="e.g. Customer Service Desk"
                    minLength={2}
                    maxLength={100}
                    required
                  />
                </label>

                <label>
                  Counter number
                  <input
                    type="number"
                    name="counterNumber"
                    value={form.counterNumber}
                    onChange={handleChange}
                    min="1"
                    step="1"
                    required
                  />
                </label>

                {modal.type === "create" ? (
                  <>
                    <label>
                      Branch
                      <select
                        name="branchId"
                        value={form.branchId}
                        onChange={handleChange}
                        required
                      >
                        <option value="">Select a branch</option>
                        {activeBranches.map((branch) => (
                          <option
                            key={branch.branchId}
                            value={branch.branchId}
                          >
                            {branch.branchName}
                          </option>
                        ))}
                      </select>
                    </label>

                    <label>
                      Service
                      <select
                        name="serviceId"
                        value={form.serviceId}
                        onChange={handleChange}
                        required
                      >
                        <option value="">Select a service</option>
                        {activeServices.map((service) => (
                          <option
                            key={service.serviceId}
                            value={service.serviceId}
                          >
                            {service.serviceName}
                          </option>
                        ))}
                      </select>
                    </label>
                  </>
                ) : (
                  <div className="counter-fixed-fields">
                    <div>
                      <span>Branch</span>
                      <strong>{modal.counter.branchName}</strong>
                    </div>
                    <div>
                      <span>Service</span>
                      <strong>{modal.counter.serviceName}</strong>
                    </div>
                    <small>
                      Branch and service cannot be changed when editing
                      a counter.
                    </small>
                  </div>
                )}

                <label>
                  Assigned employee
                  <select
                    name="assignedStaffId"
                    value={form.assignedStaffId}
                    onChange={handleChange}
                  >
                    <option value="">No employee assigned</option>
                    {eligibleEmployees.map((employee) => (
                      <option
                        key={employee.userId}
                        value={employee.userId}
                      >
                        {employee.fullName}
                      </option>
                    ))}
                  </select>
                  <small>
                    Only active employees assigned to this branch and
                    service are listed.
                  </small>
                </label>

                {form.branchId &&
                  form.serviceId &&
                  eligibleEmployees.length === 0 && (
                    <div className="counter-info">
                      No eligible employees are currently assigned to
                      this branch and service. You can still create the
                      counter without assigning an employee.
                    </div>
                  )}

                <div className="counter-modal-actions">
                  <button
                    type="button"
                    className="counter-secondary-btn"
                    onClick={closeModal}
                    disabled={saving}
                  >
                    Cancel
                  </button>
                  <button
                    type="submit"
                    className="counter-primary-btn"
                    disabled={saving}
                  >
                    {saving
                      ? "Saving..."
                      : modal.type === "create"
                        ? "Create counter"
                        : "Save changes"}
                  </button>
                </div>
              </form>
            )}
          </div>
        </div>
      )}
    </div>
  );
}
