
import { useCallback, useEffect, useMemo, useState } from "react";
import branchService from "../../services/admin/branchService";
import "./Branches.css";

const emptyForm = {
  branchName: "",
  address: "",
  phoneNumber: "",
};

function getField(object, camelCase, pascalCase) {
  return object?.[camelCase] ?? object?.[pascalCase] ?? null;
}

function normalizeBranch(branch) {
  return {
    branchId: getField(branch, "branchId", "BranchId"),
    organizationId: getField(branch, "organizationId", "OrganizationId"),
    branchName: getField(branch, "branchName", "BranchName") ?? "",
    address: getField(branch, "address", "Address") ?? "",
    phoneNumber: getField(branch, "phoneNumber", "PhoneNumber") ?? "",
    isActive: Boolean(getField(branch, "isActive", "IsActive")),
    createdAt: getField(branch, "createdAt", "CreatedAt"),
    employeeCount: getField(branch, "employeeCount", "EmployeeCount") ?? 0,
    counterCount: getField(branch, "counterCount", "CounterCount") ?? 0,
  };
}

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

function Branches() {
  const [branches, setBranches] = useState([]);
  const [search, setSearch] = useState("");
  const [loading, setLoading] = useState(true);
  const [pageError, setPageError] = useState("");
  const [actionError, setActionError] = useState("");
  const [saving, setSaving] = useState(false);
  const [statusUpdatingId, setStatusUpdatingId] = useState(null);

  const [modal, setModal] = useState(null);
  const [selectedBranch, setSelectedBranch] = useState(null);

  const [form, setForm] = useState(emptyForm);
  const [formErrors, setFormErrors] = useState({});

  const loadBranches = useCallback(async () => {
    setLoading(true);
    setPageError("");

    try {
      const response = await branchService.getAll();

      const items = Array.isArray(response)
        ? response
        : response?.branches ?? response?.Branches ?? [];

      setBranches(items.map(normalizeBranch));
    } catch (error) {
      setPageError(getErrorMessage(error));
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    loadBranches();
  }, [loadBranches]);

  const filteredBranches = useMemo(() => {
    const query = search.trim().toLowerCase();

    if (!query) return branches;

    return branches.filter((branch) =>
      [
        branch.branchName,
        branch.address,
        branch.phoneNumber,
      ]
        .join(" ")
        .toLowerCase()
        .includes(query)
    );
  }, [branches, search]);

  const activeCount = branches.filter((branch) => branch.isActive).length;
  const inactiveCount = branches.length - activeCount;

  function openCreateModal() {
    setForm(emptyForm);
    setFormErrors({});
    setActionError("");
    setSelectedBranch(null);
    setModal("create");
  }

  async function openEditModal(branch) {
    setActionError("");
    setFormErrors({});
    setSelectedBranch(branch);
    setModal("edit");

    try {
      const response = await branchService.getById(branch.branchId);
      const details = normalizeBranch(response);

      setSelectedBranch(details);
      setForm({
        branchName: details.branchName,
        address: details.address,
        phoneNumber: details.phoneNumber,
      });
    } catch (error) {
      setActionError(getErrorMessage(error));
    }
  }

  async function openDetailsModal(branch) {
    setActionError("");
    setSelectedBranch(branch);
    setModal("details");

    try {
      const response = await branchService.getById(branch.branchId);
      setSelectedBranch(normalizeBranch(response));
    } catch (error) {
      setActionError(getErrorMessage(error));
    }
  }

  function closeModal(force = false) {
  if (saving && !force) return;

  setModal(null);
  setSelectedBranch(null);
  setForm(emptyForm);
  setFormErrors({});
  setActionError("");
}

  function handleInputChange(event) {
    const { name, value } = event.target;

    setForm((previous) => ({
      ...previous,
      [name]: value,
    }));

    setFormErrors((previous) => ({
      ...previous,
      [name]: "",
    }));
  }

  function validateForm() {
    const errors = {};
    const branchName = form.branchName.trim();
    const address = form.address.trim();
    const phoneNumber = form.phoneNumber.trim();

    if (!branchName) {
      errors.branchName = "Branch name is required.";
    } else if (branchName.length < 2 || branchName.length > 150) {
      errors.branchName = "Branch name must contain 2–150 characters.";
    }

    if (address.length > 250) {
      errors.address = "Address cannot exceed 250 characters.";
    }

    if (phoneNumber.length > 20) {
      errors.phoneNumber = "Phone number cannot exceed 20 characters.";
    }

    setFormErrors(errors);
    return Object.keys(errors).length === 0;
  }

  async function handleSubmit(event) {
    event.preventDefault();
    setActionError("");

    if (!validateForm()) return;

    const payload = {
      branchName: form.branchName.trim(),
      address: form.address.trim() || null,
      phoneNumber: form.phoneNumber.trim() || null,
    };

    setSaving(true);

    try {
      if (modal === "create") {
        await branchService.create(payload);
      } else {
        await branchService.update(selectedBranch.branchId, payload);
      }

      closeModal(true);
      await loadBranches();
    } catch (error) {
      setActionError(getErrorMessage(error));
    } finally {
      setSaving(false);
    }
  }

  async function handleStatusChange(branch) {
    const nextStatus = !branch.isActive;

    const confirmed = window.confirm(
      nextStatus
        ? `Activate "${branch.branchName}"?`
        : `Deactivate "${branch.branchName}"? Active employees or counters may prevent deactivation.`
    );

    if (!confirmed) return;

    setActionError("");
    setStatusUpdatingId(branch.branchId);

    try {
      await branchService.updateStatus(branch.branchId, nextStatus);
      await loadBranches();
    } catch (error) {
      setActionError(getErrorMessage(error));
    } finally {
      setStatusUpdatingId(null);
    }
  }

  return (
    <div className="admin-branches">
      <div className="admin-branches-header">
        <div>
          <p className="admin-branches-eyebrow">ORGANIZATION MANAGEMENT</p>
          <h1>Branches</h1>
          <p className="admin-branches-subtitle">
            Manage the locations and operational branches of your organization.
          </p>
        </div>

        <button
          type="button"
          className="admin-branches-primary-btn"
          onClick={openCreateModal}
        >
          <span>+</span> Add branch
        </button>
      </div>

      <div className="admin-branches-stats">
        <div className="admin-branches-stat-card">
          <span>Total branches</span>
          <strong>{branches.length}</strong>
        </div>

        <div className="admin-branches-stat-card">
          <span>Active branches</span>
          <strong>{activeCount}</strong>
        </div>

        <div className="admin-branches-stat-card">
          <span>Inactive branches</span>
          <strong>{inactiveCount}</strong>
        </div>
      </div>

      {pageError && (
        <div className="admin-branches-alert admin-branches-alert-error">
          <span>{pageError}</span>
          <button type="button" onClick={loadBranches}>
            Retry
          </button>
        </div>
      )}

      {actionError && !modal && (
        <div className="admin-branches-alert admin-branches-alert-error">
          {actionError}
          <button
            type="button"
            onClick={() => setActionError("")}
            aria-label="Dismiss error"
          >
            ×
          </button>
        </div>
      )}

      <section className="admin-branches-panel">
        <div className="admin-branches-toolbar">
          <div>
            <h2>All branches</h2>
            <p>View and manage your organization's branches.</p>
          </div>

          <div className="admin-branches-search">
            <span aria-hidden="true">⌕</span>
            <input
              type="search"
              placeholder="Search branches..."
              value={search}
              onChange={(event) => setSearch(event.target.value)}
            />
          </div>
        </div>

        {loading ? (
          <div className="admin-branches-state">
            <div className="admin-branches-spinner" />
            <p>Loading branches...</p>
          </div>
        ) : filteredBranches.length === 0 ? (
          <div className="admin-branches-state">
            <div className="admin-branches-empty-icon">⌂</div>
            <h3>
              {search ? "No matching branches" : "No branches yet"}
            </h3>
            <p>
              {search
                ? "Try another search term."
                : "Create your first branch to start organizing your locations."}
            </p>

            {!search && (
              <button
                type="button"
                className="admin-branches-primary-btn"
                onClick={openCreateModal}
              >
                Add your first branch
              </button>
            )}
          </div>
        ) : (
          <div className="admin-branches-table-wrapper">
            <table className="admin-branches-table">
              <thead>
                <tr>
                  <th>Branch</th>
                  <th>Contact</th>
                  <th>Employees</th>
                  <th>Counters</th>
                  <th>Status</th>
                  <th className="admin-branches-actions-heading">Actions</th>
                </tr>
              </thead>

              <tbody>
                {filteredBranches.map((branch) => (
                  <tr key={branch.branchId}>
                    <td>
                      <div className="admin-branches-name">
                        <div className="admin-branches-avatar">
                          {branch.branchName.charAt(0).toUpperCase()}
                        </div>
                        <div>
                          <strong>{branch.branchName}</strong>
                          <span>
                            Branch #{branch.branchId}
                          </span>
                        </div>
                      </div>
                    </td>

                    <td>
                      <div className="admin-branches-contact">
                        <span>{branch.address || "No address"}</span>
                        <span>{branch.phoneNumber || "No phone number"}</span>
                      </div>
                    </td>

                    <td>{branch.employeeCount}</td>
                    <td>{branch.counterCount}</td>

                    <td>
                      <span
                        className={`admin-branches-status ${
                          branch.isActive ? "is-active" : "is-inactive"
                        }`}
                      >
                        {branch.isActive ? "Active" : "Inactive"}
                      </span>
                    </td>

                    <td>
                      <div className="admin-branches-row-actions">
                        <button
                          type="button"
                          onClick={() => openDetailsModal(branch)}
                          title="View branch"
                        >
                          View
                        </button>

                        <button
                          type="button"
                          onClick={() => openEditModal(branch)}
                          title="Edit branch"
                        >
                          Edit
                        </button>

                        <button
                          type="button"
                          className={
                            branch.isActive
                              ? "admin-branches-deactivate"
                              : "admin-branches-activate"
                          }
                          disabled={statusUpdatingId === branch.branchId}
                          onClick={() => handleStatusChange(branch)}
                          title={branch.isActive ? "Deactivate branch" : "Activate branch"}
                        >
                          {statusUpdatingId === branch.branchId
                            ? "Updating..."
                            : branch.isActive
                              ? "Deactivate"
                              : "Activate"}
                        </button>
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}

        {!loading && filteredBranches.length > 0 && (
          <div className="admin-branches-table-footer">
            Showing {filteredBranches.length} of {branches.length} branches
          </div>
        )}
      </section>

      {modal && (
        <div
          className="admin-branches-modal-backdrop"
          onMouseDown={(event) => {
            if (event.target === event.currentTarget) closeModal();
          }}
        >
          <section
            className="admin-branches-modal"
            role="dialog"
            aria-modal="true"
            aria-labelledby="admin-branches-modal-title"
          >
            <div className="admin-branches-modal-header">
              <div>
                <p className="admin-branches-eyebrow">
                  {modal === "create"
                    ? "NEW LOCATION"
                    : modal === "edit"
                      ? "UPDATE LOCATION"
                      : "BRANCH INFORMATION"}
                </p>

                <h2 id="admin-branches-modal-title">
                  {modal === "create"
                    ? "Create branch"
                    : modal === "edit"
                      ? "Edit branch"
                      : "Branch details"}
                </h2>
              </div>

              <button
                type="button"
                className="admin-branches-modal-close"
                onClick={closeModal}
                disabled={saving}
                aria-label="Close modal"
              >
                ×
              </button>
            </div>

            {actionError && (
              <div className="admin-branches-alert admin-branches-alert-error">
                {actionError}
              </div>
            )}

            {modal === "details" ? (
              <div className="admin-branches-details">
                {!selectedBranch ? (
                  <p>Loading branch details...</p>
                ) : (
                  <>
                    <div className="admin-branches-detail-heading">
                      <div className="admin-branches-avatar large">
                        {selectedBranch.branchName.charAt(0).toUpperCase()}
                      </div>
                      <div>
                        <h3>{selectedBranch.branchName}</h3>
                        <span
                          className={`admin-branches-status ${
                            selectedBranch.isActive ? "is-active" : "is-inactive"
                          }`}
                        >
                          {selectedBranch.isActive ? "Active" : "Inactive"}
                        </span>
                      </div>
                    </div>

                    <div className="admin-branches-detail-grid">
                      <div>
                        <span>Branch ID</span>
                        <strong>{selectedBranch.branchId}</strong>
                      </div>

                      <div>
                        <span>Address</span>
                        <strong>{selectedBranch.address || "Not provided"}</strong>
                      </div>

                      <div>
                        <span>Phone number</span>
                        <strong>{selectedBranch.phoneNumber || "Not provided"}</strong>
                      </div>

                      <div>
                        <span>Employees</span>
                        <strong>{selectedBranch.employeeCount}</strong>
                      </div>

                      <div>
                        <span>Counters</span>
                        <strong>{selectedBranch.counterCount}</strong>
                      </div>

                      <div>
                        <span>Created</span>
                        <strong>
                          {selectedBranch.createdAt
                            ? new Date(selectedBranch.createdAt).toLocaleDateString()
                            : "Not available"}
                        </strong>
                      </div>
                    </div>
                  </>
                )}

                <div className="admin-branches-modal-footer">
                  <button
                    type="button"
                    className="admin-branches-secondary-btn"
                    onClick={closeModal}
                  >
                    Close
                  </button>
                </div>
              </div>
            ) : (
              <form onSubmit={handleSubmit} noValidate>
                <div className="admin-branches-form-group">
                  <label htmlFor="branchName">
                    Branch name <span>*</span>
                  </label>
                  <input
                    id="branchName"
                    name="branchName"
                    type="text"
                    value={form.branchName}
                    onChange={handleInputChange}
                    placeholder="e.g. Kigali Main Branch"
                    maxLength={150}
                    autoFocus
                  />
                  {formErrors.branchName && (
                    <small className="admin-branches-field-error">
                      {formErrors.branchName}
                    </small>
                  )}
                </div>

                <div className="admin-branches-form-group">
                  <label htmlFor="address">Address</label>
                  <input
                    id="address"
                    name="address"
                    type="text"
                    value={form.address}
                    onChange={handleInputChange}
                    placeholder="Enter branch address"
                    maxLength={250}
                  />
                  {formErrors.address && (
                    <small className="admin-branches-field-error">
                      {formErrors.address}
                    </small>
                  )}
                </div>

                <div className="admin-branches-form-group">
                  <label htmlFor="phoneNumber">Phone number</label>
                  <input
                    id="phoneNumber"
                    name="phoneNumber"
                    type="tel"
                    value={form.phoneNumber}
                    onChange={handleInputChange}
                    placeholder="Enter contact number"
                    maxLength={20}
                  />
                  {formErrors.phoneNumber && (
                    <small className="admin-branches-field-error">
                      {formErrors.phoneNumber}
                    </small>
                  )}
                </div>

                <div className="admin-branches-modal-footer">
                  <button
                    type="button"
                    className="admin-branches-secondary-btn"
                    onClick={closeModal}
                    disabled={saving}
                  >
                    Cancel
                  </button>

                  <button
                    type="submit"
                    className="admin-branches-primary-btn"
                    disabled={saving}
                  >
                    {saving
                      ? "Saving..."
                      : modal === "create"
                        ? "Create branch"
                        : "Save changes"}
                  </button>
                </div>
              </form>
            )}
          </section>
        </div>
      )}
    </div>
  );
}

export default Branches;
