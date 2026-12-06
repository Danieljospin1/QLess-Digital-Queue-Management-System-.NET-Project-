
import { useCallback, useEffect, useMemo, useState } from "react";
import employeeService from "../../services/admin/employeeService";
import branchService from "../../services/admin/branchService";
import "./Employees.css";

const emptyForm = {
  fullName: "",
  email: "",
  phoneNumber: "",
  temporaryPassword: "",
  branchId: "",
};

function getErrorMessage(error) {
  const data = error?.response?.data;

  if (typeof data === "string") return data;

  return (
    data?.message ||
    data?.Message ||
    data?.detail ||
    data?.title ||
    error?.message ||
    "Something went wrong. Please try again."
  );
}

function normalizeEmployee(employee) {
  return {
    userId: employee.userId ?? employee.UserId,
    fullName: employee.fullName ?? employee.FullName ?? "",
    email: employee.email ?? employee.Email ?? "",
    phoneNumber: employee.phoneNumber ?? employee.PhoneNumber ?? "",
    isActive: employee.isActive ?? employee.IsActive ?? false,
    mfaEnabled: employee.mfaEnabled ?? employee.MfaEnabled ?? false,
    createdAt: employee.createdAt ?? employee.CreatedAt,
    branchId: employee.branchId ?? employee.BranchId,
    branchName: employee.branchName ?? employee.BranchName ?? "Unknown branch",
  };
}

function normalizeBranch(branch) {
  return {
    branchId: branch.branchId ?? branch.BranchId,
    branchName: branch.branchName ?? branch.BranchName ?? "",
    isActive: branch.isActive ?? branch.IsActive ?? false,
  };
}

function formatDate(value) {
  if (!value) return "—";

  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return "—";

  return date.toLocaleDateString(undefined, {
    year: "numeric",
    month: "short",
    day: "numeric",
  });
}

function formatDateTime(value) {
  if (!value) return "—";

  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return "—";

  return date.toLocaleString(undefined, {
    dateStyle: "medium",
    timeStyle: "short",
  });
}

export default function Employees() {
  const [employees, setEmployees] = useState([]);
  const [branches, setBranches] = useState([]);

  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [pageError, setPageError] = useState("");
  const [successMessage, setSuccessMessage] = useState("");

  const [search, setSearch] = useState("");
  const [branchFilter, setBranchFilter] = useState("all");
  const [statusFilter, setStatusFilter] = useState("all");

  const [modalMode, setModalMode] = useState(null);
  const [selectedEmployee, setSelectedEmployee] = useState(null);
  const [form, setForm] = useState(emptyForm);
  const [formError, setFormError] = useState("");

  const [invitation, setInvitation] = useState(null);

  const loadData = useCallback(async () => {
    setLoading(true);
    setPageError("");

    try {
      const [employeeData, branchData] = await Promise.all([
        employeeService.getAll(),
        branchService.getAll(),
      ]);

      setEmployees(
        (Array.isArray(employeeData) ? employeeData : []).map(
          normalizeEmployee
        )
      );

      setBranches(
        (Array.isArray(branchData) ? branchData : []).map(normalizeBranch)
      );
    } catch (error) {
      setPageError(getErrorMessage(error));
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    loadData();
  }, [loadData]);

  const activeBranches = useMemo(
    () => branches.filter((branch) => branch.isActive),
    [branches]
  );

  const filteredEmployees = useMemo(() => {
    const query = search.trim().toLowerCase();

    return employees.filter((employee) => {
      const matchesSearch =
        !query ||
        employee.fullName.toLowerCase().includes(query) ||
        employee.email.toLowerCase().includes(query) ||
        employee.phoneNumber.toLowerCase().includes(query);

      const matchesBranch =
        branchFilter === "all" ||
        String(employee.branchId) === branchFilter;

      const matchesStatus =
        statusFilter === "all" ||
        (statusFilter === "active" && employee.isActive) ||
        (statusFilter === "inactive" && !employee.isActive);

      return matchesSearch && matchesBranch && matchesStatus;
    });
  }, [employees, search, branchFilter, statusFilter]);

  const stats = useMemo(
    () => ({
      total: employees.length,
      active: employees.filter((employee) => employee.isActive).length,
      inactive: employees.filter((employee) => !employee.isActive).length,
      mfaEnabled: employees.filter((employee) => employee.mfaEnabled).length,
    }),
    [employees]
  );

  function openCreateModal() {
    setForm(emptyForm);
    setSelectedEmployee(null);
    setFormError("");
    setModalMode("create");
  }

  function openEditModal(employee) {
    setSelectedEmployee(employee);
    setForm({
      fullName: employee.fullName,
      email: employee.email,
      phoneNumber: employee.phoneNumber,
      temporaryPassword: "",
      branchId: String(employee.branchId),
    });
    setFormError("");
    setModalMode("edit");
  }

  function openDetailsModal(employee) {
    setSelectedEmployee(employee);
    setModalMode("details");
  }

  function closeModal(force = false) {
    if (saving && !force) return;

    setModalMode(null);
    setSelectedEmployee(null);
    setForm(emptyForm);
    setFormError("");
  }

  function handleInputChange(event) {
    const { name, value } = event.target;

    setForm((current) => ({
      ...current,
      [name]: value,
    }));
  }

  function validateForm() {
    if (form.fullName.trim().length < 2) {
      return "Full name must contain at least 2 characters.";
    }

    if (form.fullName.trim().length > 150) {
      return "Full name cannot exceed 150 characters.";
    }

    if (!form.email.trim()) {
      return "Email address is required.";
    }

    if (form.email.trim().length > 150) {
      return "Email cannot exceed 150 characters.";
    }

    const emailPattern = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;
    if (!emailPattern.test(form.email.trim())) {
      return "Enter a valid email address.";
    }

    if (form.phoneNumber.trim().length > 20) {
      return "Phone number cannot exceed 20 characters.";
    }

    if (modalMode === "create") {
      if (form.temporaryPassword.length < 8) {
        return "Temporary password must contain at least 8 characters.";
      }

      if (form.temporaryPassword.length > 100) {
        return "Temporary password cannot exceed 100 characters.";
      }

      if (!form.branchId) {
        return "Select a branch for this employee.";
      }

      const selectedBranch = activeBranches.find(
        (branch) => String(branch.branchId) === form.branchId
      );

      if (!selectedBranch) {
        return "Select an active branch.";
      }
    }

    return "";
  }

  async function handleSubmit(event) {
    event.preventDefault();
    setFormError("");
    setSuccessMessage("");

    const validationError = validateForm();

    if (validationError) {
      setFormError(validationError);
      return;
    }

    setSaving(true);

    try {
      if (modalMode === "create") {
        const payload = {
          fullName: form.fullName.trim(),
          email: form.email.trim(),
          phoneNumber: form.phoneNumber.trim() || null,
          temporaryPassword: form.temporaryPassword,
          branchId: Number(form.branchId),
        };

        const response = await employeeService.create(payload);

        setInvitation({
          userId: response.userId ?? response.UserId,
          fullName: response.fullName ?? response.FullName,
          email: response.email ?? response.Email,
          branchId: response.branchId ?? response.BranchId,
          enrollmentToken:
            response.enrollmentToken ?? response.EnrollmentToken,
          enrollmentExpiresAt:
            response.enrollmentExpiresAt ?? response.EnrollmentExpiresAt,
        });

        closeModal(true);
        await loadData();
      } else {
        const payload = {
          fullName: form.fullName.trim(),
          // The current backend DTO requires Email, but the controller
          // does not update it. Send the existing value unchanged.
          email: selectedEmployee.email,
          phoneNumber: form.phoneNumber.trim() || null,
        };

        await employeeService.update(selectedEmployee.userId, payload);

        closeModal(true);
        setSuccessMessage("Employee information updated successfully.");
        await loadData();
      }
    } catch (error) {
      setFormError(getErrorMessage(error));
    } finally {
      setSaving(false);
    }
  }

  async function handleStatusChange(employee) {
    const action = employee.isActive ? "deactivate" : "activate";

    const confirmed = window.confirm(
      employee.isActive
        ? `Deactivate ${employee.fullName}? Their counter assignments will be released if the operation succeeds.`
        : `Reactivate ${employee.fullName}?`
    );

    if (!confirmed) return;

    setPageError("");
    setSuccessMessage("");

    try {
      if (employee.isActive) {
        await employeeService.deactivate(employee.userId);
        setSuccessMessage("Employee deactivated successfully.");
      } else {
        await employeeService.activate(employee.userId);
        setSuccessMessage("Employee reactivated successfully.");
      }

      await loadData();
    } catch (error) {
      setPageError(getErrorMessage(error));
    }
  }

  async function copyEnrollmentToken() {
    if (!invitation?.enrollmentToken) return;

    try {
      await navigator.clipboard.writeText(invitation.enrollmentToken);
      setSuccessMessage("MFA enrollment token copied.");
    } catch {
      setPageError("Could not copy the token. Select and copy it manually.");
    }
  }

  function closeInvitation() {
    setInvitation(null);
    setSuccessMessage("");
  }

  return (
    <div className="admin-employees">
      <div className="admin-employees-header">
        <div>
          <p className="admin-employees-eyebrow">ADMINISTRATION</p>
          <h1>Employees</h1>
          <p className="admin-employees-subtitle">
            Create and manage employee accounts in your organization.
          </p>
        </div>

        <button
          type="button"
          className="employee-primary-button"
          onClick={openCreateModal}
          disabled={activeBranches.length === 0}
          title={
            activeBranches.length === 0
              ? "Create an active branch before adding employees."
              : ""
          }
        >
          <span>+</span> Add employee
        </button>
      </div>

      {pageError && (
        <div className="employee-alert employee-alert-error">
          <span>{pageError}</span>
          <button type="button" onClick={() => setPageError("")}>
            Dismiss
          </button>
        </div>
      )}

      {successMessage && (
        <div className="employee-alert employee-alert-success">
          <span>{successMessage}</span>
          <button type="button" onClick={() => setSuccessMessage("")}>
            Dismiss
          </button>
        </div>
      )}

      <div className="employee-stats-grid">
        <div className="employee-stat-card">
          <span className="employee-stat-label">Total employees</span>
          <strong>{stats.total}</strong>
          <span className="employee-stat-note">Registered accounts</span>
        </div>

        <div className="employee-stat-card">
          <span className="employee-stat-label">Active employees</span>
          <strong>{stats.active}</strong>
          <span className="employee-stat-note">Currently active accounts</span>
        </div>

        <div className="employee-stat-card">
          <span className="employee-stat-label">Inactive employees</span>
          <strong>{stats.inactive}</strong>
          <span className="employee-stat-note">Deactivated accounts</span>
        </div>

        <div className="employee-stat-card">
          <span className="employee-stat-label">MFA enabled</span>
          <strong>{stats.mfaEnabled}</strong>
          <span className="employee-stat-note">Authenticator configured</span>
        </div>
      </div>

      <section className="employee-list-panel">
        <div className="employee-list-heading">
          <div>
            <h2>Employee accounts</h2>
            <p>Manage employee access and account information.</p>
          </div>
          <span className="employee-result-count">
            {filteredEmployees.length} result
            {filteredEmployees.length === 1 ? "" : "s"}
          </span>
        </div>

        <div className="employee-toolbar">
          <div className="employee-search">
            <span aria-hidden="true">⌕</span>
            <input
              type="search"
              placeholder="Search by name, email or phone..."
              value={search}
              onChange={(event) => setSearch(event.target.value)}
            />
          </div>

          <select
            aria-label="Filter by branch"
            value={branchFilter}
            onChange={(event) => setBranchFilter(event.target.value)}
          >
            <option value="all">All branches</option>
            {branches.map((branch) => (
              <option key={branch.branchId} value={String(branch.branchId)}>
                {branch.branchName}
              </option>
            ))}
          </select>

          <select
            aria-label="Filter by status"
            value={statusFilter}
            onChange={(event) => setStatusFilter(event.target.value)}
          >
            <option value="all">All statuses</option>
            <option value="active">Active</option>
            <option value="inactive">Inactive</option>
          </select>

          <button
            type="button"
            className="employee-refresh-button"
            onClick={loadData}
            disabled={loading}
          >
            Refresh
          </button>
        </div>

        {loading ? (
          <div className="employee-table-state">
            <div className="employee-spinner" />
            <p>Loading employees...</p>
          </div>
        ) : filteredEmployees.length === 0 ? (
          <div className="employee-table-state">
            <div className="employee-empty-icon">◎</div>
            <h3>No employees found</h3>
            <p>
              {employees.length === 0
                ? "Create your first employee account to get started."
                : "Try changing your search or filters."}
            </p>
            {employees.length === 0 && activeBranches.length > 0 && (
              <button
                type="button"
                className="employee-primary-button"
                onClick={openCreateModal}
              >
                Add employee
              </button>
            )}
          </div>
        ) : (
          <div className="employee-table-wrapper">
            <table className="employee-table">
              <thead>
                <tr>
                  <th>Employee</th>
                  <th>Branch</th>
                  <th>Phone</th>
                  <th>MFA</th>
                  <th>Status</th>
                  <th>Joined</th>
                  <th>Actions</th>
                </tr>
              </thead>

              <tbody>
                {filteredEmployees.map((employee) => (
                  <tr key={employee.userId}>
                    <td>
                      <div className="employee-identity">
                        <div className="employee-avatar">
                          {employee.fullName.charAt(0).toUpperCase()}
                        </div>
                        <div>
                          <strong>{employee.fullName}</strong>
                          <span>{employee.email}</span>
                        </div>
                      </div>
                    </td>

                    <td>{employee.branchName}</td>
                    <td>{employee.phoneNumber || "—"}</td>

                    <td>
                      <span
                        className={`employee-status-pill ${
                          employee.mfaEnabled
                            ? "employee-status-active"
                            : "employee-status-pending"
                        }`}
                      >
                        {employee.mfaEnabled ? "Enabled" : "Not enabled"}
                      </span>
                    </td>

                    <td>
                      <span
                        className={`employee-status-pill ${
                          employee.isActive
                            ? "employee-status-active"
                            : "employee-status-inactive"
                        }`}
                      >
                        {employee.isActive ? "Active" : "Inactive"}
                      </span>
                    </td>

                    <td>{formatDate(employee.createdAt)}</td>

                    <td>
                      <div className="employee-row-actions">
                        <button
                          type="button"
                          onClick={() => openDetailsModal(employee)}
                        >
                          View
                        </button>
                        <button
                          type="button"
                          onClick={() => openEditModal(employee)}
                        >
                          Edit
                        </button>
                        <button
                          type="button"
                          className={
                            employee.isActive
                              ? "employee-action-danger"
                              : "employee-action-success"
                          }
                          onClick={() => handleStatusChange(employee)}
                        >
                          {employee.isActive ? "Deactivate" : "Activate"}
                        </button>
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>

      {modalMode && (
        <div
          className="employee-modal-backdrop"
          onMouseDown={(event) => {
            if (event.target === event.currentTarget) closeModal();
          }}
        >
          <section
            className="employee-modal"
            role="dialog"
            aria-modal="true"
            aria-labelledby="employee-modal-title"
          >
            <div className="employee-modal-header">
              <div>
                <p className="employee-modal-eyebrow">
                  {modalMode === "create"
                    ? "NEW ACCOUNT"
                    : modalMode === "edit"
                      ? "ACCOUNT MANAGEMENT"
                      : "EMPLOYEE INFORMATION"}
                </p>
                <h2 id="employee-modal-title">
                  {modalMode === "create"
                    ? "Create employee"
                    : modalMode === "edit"
                      ? "Edit employee"
                      : "Employee details"}
                </h2>
              </div>

              <button
                type="button"
                className="employee-modal-close"
                onClick={() => closeModal()}
                aria-label="Close dialog"
              >
                ×
              </button>
            </div>

            {modalMode === "details" ? (
              <div className="employee-details">
                <div className="employee-details-profile">
                  <div className="employee-details-avatar">
                    {selectedEmployee.fullName.charAt(0).toUpperCase()}
                  </div>
                  <div>
                    <h3>{selectedEmployee.fullName}</h3>
                    <p>{selectedEmployee.email}</p>
                  </div>
                </div>

                <div className="employee-details-grid">
                  <div>
                    <span>Employee ID</span>
                    <strong>{selectedEmployee.userId}</strong>
                  </div>
                  <div>
                    <span>Branch</span>
                    <strong>{selectedEmployee.branchName}</strong>
                  </div>
                  <div>
                    <span>Phone number</span>
                    <strong>{selectedEmployee.phoneNumber || "Not provided"}</strong>
                  </div>
                  <div>
                    <span>Account status</span>
                    <strong>{selectedEmployee.isActive ? "Active" : "Inactive"}</strong>
                  </div>
                  <div>
                    <span>MFA status</span>
                    <strong>
                      {selectedEmployee.mfaEnabled ? "Enabled" : "Not enabled"}
                    </strong>
                  </div>
                  <div>
                    <span>Date created</span>
                    <strong>{formatDateTime(selectedEmployee.createdAt)}</strong>
                  </div>
                </div>

                <div className="employee-modal-footer">
                  <button
                    type="button"
                    className="employee-secondary-button"
                    onClick={() => closeModal()}
                  >
                    Close
                  </button>
                  <button
                    type="button"
                    className="employee-primary-button"
                    onClick={() => openEditModal(selectedEmployee)}
                  >
                    Edit employee
                  </button>
                </div>
              </div>
            ) : (
              <form onSubmit={handleSubmit}>
                {formError && (
                  <div className="employee-alert employee-alert-error">
                    {formError}
                  </div>
                )}

                <div className="employee-form-grid">
                  <label className="employee-form-field employee-form-full">
                    <span>Full name *</span>
                    <input
                      name="fullName"
                      value={form.fullName}
                      onChange={handleInputChange}
                      placeholder="Enter employee's full name"
                      maxLength={150}
                      required
                    />
                  </label>

                  <label className="employee-form-field employee-form-full">
                    <span>Email address *</span>
                    <input
                      type="email"
                      name="email"
                      value={form.email}
                      onChange={handleInputChange}
                      placeholder="employee@example.com"
                      maxLength={150}
                      required
                      disabled={modalMode === "edit"}
                    />
                    {modalMode === "edit" && (
                      <small>
                        Email editing is not supported by the current backend.
                      </small>
                    )}
                  </label>

                  <label className="employee-form-field employee-form-full">
                    <span>Phone number</span>
                    <input
                      type="tel"
                      name="phoneNumber"
                      value={form.phoneNumber}
                      onChange={handleInputChange}
                      placeholder="Enter phone number"
                      maxLength={20}
                    />
                  </label>

                  {modalMode === "create" && (
                    <>
                      <label className="employee-form-field employee-form-full">
                        <span>Branch *</span>
                        <select
                          name="branchId"
                          value={form.branchId}
                          onChange={handleInputChange}
                          required
                        >
                          <option value="">Select a branch</option>
                          {activeBranches.map((branch) => (
                            <option
                              key={branch.branchId}
                              value={String(branch.branchId)}
                            >
                              {branch.branchName}
                            </option>
                          ))}
                        </select>
                        <small>
                          Only active branches can receive new employees.
                        </small>
                      </label>

                      <label className="employee-form-field employee-form-full">
                        <span>Temporary password *</span>
                        <input
                          type="password"
                          name="temporaryPassword"
                          value={form.temporaryPassword}
                          onChange={handleInputChange}
                          placeholder="At least 8 characters"
                          minLength={8}
                          maxLength={100}
                          autoComplete="new-password"
                          required
                        />
                        <small>
                          The employee will be required to change this password
                          and complete MFA enrollment.
                        </small>
                      </label>
                    </>
                  )}
                </div>

                <div className="employee-modal-footer">
                  <button
                    type="button"
                    className="employee-secondary-button"
                    onClick={() => closeModal()}
                    disabled={saving}
                  >
                    Cancel
                  </button>

                  <button
                    type="submit"
                    className="employee-primary-button"
                    disabled={saving}
                  >
                    {saving
                      ? "Saving..."
                      : modalMode === "create"
                        ? "Create employee"
                        : "Save changes"}
                  </button>
                </div>
              </form>
            )}
          </section>
        </div>
      )}

      {invitation && (
        <div className="employee-modal-backdrop">
          <section
            className="employee-modal employee-invitation-modal"
            role="dialog"
            aria-modal="true"
            aria-labelledby="employee-invitation-title"
          >
            <div className="employee-invitation-icon">✓</div>

            <p className="employee-modal-eyebrow">ACCOUNT CREATED</p>
            <h2 id="employee-invitation-title">Employee created successfully</h2>

            <p className="employee-invitation-description">
              The employee account for <strong>{invitation.fullName}</strong>{" "}
              has been created. Provide the enrollment token to the employee
              so they can complete authenticator setup.
            </p>

            <div className="employee-invitation-information">
              <span>Email address</span>
              <strong>{invitation.email}</strong>

              <span>Employee ID</span>
              <strong>{invitation.userId}</strong>

              <span>MFA enrollment expires</span>
              <strong>{formatDateTime(invitation.enrollmentExpiresAt)}</strong>
            </div>

            <label className="employee-form-field employee-token-field">
              <span>MFA enrollment token</span>
              <textarea
                readOnly
                value={invitation.enrollmentToken || ""}
                rows={3}
              />
            </label>

            <div className="employee-modal-footer">
              <button
                type="button"
                className="employee-secondary-button"
                onClick={closeInvitation}
              >
                Close
              </button>
              <button
                type="button"
                className="employee-primary-button"
                onClick={copyEnrollmentToken}
                disabled={!invitation.enrollmentToken}
              >
                Copy enrollment token
              </button>
            </div>
          </section>
        </div>
      )}
    </div>
  );
}
