
import { useCallback, useEffect, useMemo, useState } from "react";
import serviceService from "../../services/admin/serviceService";
import "./Services.css";

const emptyForm = {
  serviceName: "",
  description: "",
  estimatedDuration: "",
};

function getField(object, camelCase, pascalCase) {
  return object?.[camelCase] ?? object?.[pascalCase] ?? null;
}

function normalizeService(service) {
  return {
    serviceId: getField(service, "serviceId", "ServiceId"),
    serviceName: getField(service, "serviceName", "ServiceName") ?? "",
    description: getField(service, "description", "Description") ?? "",
    estimatedDuration:
      getField(service, "estimatedDuration", "EstimatedDuration") ?? 0,
    isActive: Boolean(getField(service, "isActive", "IsActive")),
    createdAt: getField(service, "createdAt", "CreatedAt"),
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

function Services() {
  const [services, setServices] = useState([]);
  const [search, setSearch] = useState("");

  const [loading, setLoading] = useState(true);
  const [pageError, setPageError] = useState("");
  const [actionError, setActionError] = useState("");

  const [saving, setSaving] = useState(false);
  const [statusUpdatingId, setStatusUpdatingId] = useState(null);
  const [deletingId, setDeletingId] = useState(null);

  const [modal, setModal] = useState(null);
  const [selectedService, setSelectedService] = useState(null);

  const [form, setForm] = useState(emptyForm);
  const [formErrors, setFormErrors] = useState({});

  const loadServices = useCallback(async () => {
    setLoading(true);
    setPageError("");

    try {
      const response = await serviceService.getAll();

      const items = Array.isArray(response)
        ? response
        : response?.services ?? response?.Services ?? [];

      setServices(items.map(normalizeService));
    } catch (error) {
      setPageError(getErrorMessage(error));
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    loadServices();
  }, [loadServices]);

  const filteredServices = useMemo(() => {
    const query = search.trim().toLowerCase();

    if (!query) return services;

    return services.filter((service) =>
      [
        service.serviceName,
        service.description,
        String(service.estimatedDuration),
      ]
        .join(" ")
        .toLowerCase()
        .includes(query)
    );
  }, [services, search]);

  const activeCount = services.filter((service) => service.isActive).length;
  const inactiveCount = services.length - activeCount;

  function openCreateModal() {
    setForm(emptyForm);
    setFormErrors({});
    setActionError("");
    setSelectedService(null);
    setModal("create");
  }

  async function openEditModal(service) {
    setActionError("");
    setFormErrors({});
    setSelectedService(service);
    setModal("edit");

    try {
      const response = await serviceService.getById(service.serviceId);
      const details = normalizeService(response);

      setSelectedService(details);
      setForm({
        serviceName: details.serviceName,
        description: details.description,
        estimatedDuration: String(details.estimatedDuration),
      });
    } catch (error) {
      setActionError(getErrorMessage(error));
    }
  }

  async function openDetailsModal(service) {
    setActionError("");
    setSelectedService(null);
    setModal("details");

    try {
      const response = await serviceService.getById(service.serviceId);
      setSelectedService(normalizeService(response));
    } catch (error) {
      setActionError(getErrorMessage(error));
    }
  }

  function closeModal(force = false) {
    if (saving && !force) return;

    setModal(null);
    setSelectedService(null);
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

    const serviceName = form.serviceName.trim();
    const description = form.description.trim();
    const durationText = String(form.estimatedDuration).trim();
    const duration = Number(durationText);

    if (!serviceName) {
      errors.serviceName = "Service name is required.";
    } else if (serviceName.length < 2 || serviceName.length > 150) {
      errors.serviceName = "Service name must contain 2–150 characters.";
    }

    if (description.length > 500) {
      errors.description = "Description cannot exceed 500 characters.";
    }

    if (!durationText) {
      errors.estimatedDuration = "Estimated duration is required.";
    } else if (!Number.isInteger(duration) || duration < 1) {
      errors.estimatedDuration =
        "Estimated duration must be a positive whole number.";
    }

    setFormErrors(errors);
    return Object.keys(errors).length === 0;
  }

  async function handleSubmit(event) {
    event.preventDefault();
    setActionError("");

    if (!validateForm()) return;

    const payload = {
      serviceName: form.serviceName.trim(),
      description: form.description.trim() || null,
      estimatedDuration: Number(form.estimatedDuration),
    };

    setSaving(true);

    try {
      if (modal === "create") {
        await serviceService.create(payload);
      } else {
        await serviceService.update(selectedService.serviceId, payload);
      }

      closeModal(true);
      await loadServices();
    } catch (error) {
      setActionError(getErrorMessage(error));
    } finally {
      setSaving(false);
    }
  }

  async function handleStatusChange(service) {
    const nextStatus = !service.isActive;

    const confirmed = window.confirm(
      nextStatus
        ? `Activate "${service.serviceName}"?`
        : `Deactivate "${service.serviceName}"? This is not allowed while it has open or paused queues.`
    );

    if (!confirmed) return;

    setActionError("");
    setStatusUpdatingId(service.serviceId);

    try {
      await serviceService.updateStatus(service.serviceId, nextStatus);
      await loadServices();
    } catch (error) {
      setActionError(getErrorMessage(error));
    } finally {
      setStatusUpdatingId(null);
    }
  }

  async function handleDelete(service) {
    const confirmed = window.confirm(
      `Permanently delete "${service.serviceName}"? This action cannot be undone. If the service has associated queues or tickets, the backend will reject the deletion.`
    );

    if (!confirmed) return;

    setActionError("");
    setDeletingId(service.serviceId);

    try {
      await serviceService.delete(service.serviceId);
      await loadServices();
    } catch (error) {
      setActionError(getErrorMessage(error));
    } finally {
      setDeletingId(null);
    }
  }

  return (
    <div className="admin-services">
      <div className="admin-services-header">
        <div>
          <p className="admin-services-eyebrow">
            ORGANIZATION MANAGEMENT
          </p>
          <h1>Services</h1>
          <p className="admin-services-subtitle">
            Create and manage the services offered by your organization.
          </p>
        </div>

        <button
          type="button"
          className="admin-services-primary-btn"
          onClick={openCreateModal}
        >
          <span>+</span> Add service
        </button>
      </div>

      <div className="admin-services-stats">
        <div className="admin-services-stat-card">
          <span>Total services</span>
          <strong>{services.length}</strong>
        </div>

        <div className="admin-services-stat-card">
          <span>Active services</span>
          <strong>{activeCount}</strong>
        </div>

        <div className="admin-services-stat-card">
          <span>Inactive services</span>
          <strong>{inactiveCount}</strong>
        </div>
      </div>

      {pageError && (
        <div className="admin-services-alert admin-services-alert-error">
          <span>{pageError}</span>
          <button type="button" onClick={loadServices}>
            Retry
          </button>
        </div>
      )}

      {actionError && !modal && (
        <div className="admin-services-alert admin-services-alert-error">
          <span>{actionError}</span>
          <button
            type="button"
            onClick={() => setActionError("")}
            aria-label="Dismiss error"
          >
            ×
          </button>
        </div>
      )}

      <section className="admin-services-panel">
        <div className="admin-services-toolbar">
          <div>
            <h2>All services</h2>
            <p>Manage your organization's service catalog.</p>
          </div>

          <div className="admin-services-search">
            <span aria-hidden="true">⌕</span>
            <input
              type="search"
              placeholder="Search services..."
              value={search}
              onChange={(event) => setSearch(event.target.value)}
            />
          </div>
        </div>

        {loading ? (
          <div className="admin-services-state">
            <div className="admin-services-spinner" />
            <p>Loading services...</p>
          </div>
        ) : filteredServices.length === 0 ? (
          <div className="admin-services-state">
            <div className="admin-services-empty-icon">▤</div>

            <h3>
              {search ? "No matching services" : "No services yet"}
            </h3>

            <p>
              {search
                ? "Try another search term."
                : "Create your first service to build your organization's service catalog."}
            </p>

            {!search && (
              <button
                type="button"
                className="admin-services-primary-btn"
                onClick={openCreateModal}
              >
                Add your first service
              </button>
            )}
          </div>
        ) : (
          <div className="admin-services-table-wrapper">
            <table className="admin-services-table">
              <thead>
                <tr>
                  <th>Service</th>
                  <th>Estimated duration</th>
                  <th>Status</th>
                  <th>Created</th>
                  <th className="admin-services-actions-heading">
                    Actions
                  </th>
                </tr>
              </thead>

              <tbody>
                {filteredServices.map((service) => (
                  <tr key={service.serviceId}>
                    <td>
                      <div className="admin-services-name">
                        <div className="admin-services-avatar">
                          {service.serviceName.charAt(0).toUpperCase()}
                        </div>

                        <div>
                          <strong>{service.serviceName}</strong>
                          <span>
                            {service.description || "No description"}
                          </span>
                        </div>
                      </div>
                    </td>

                    <td>
                      <span className="admin-services-duration">
                        {service.estimatedDuration}
                      </span>
                    </td>

                    <td>
                      <span
                        className={`admin-services-status ${
                          service.isActive ? "is-active" : "is-inactive"
                        }`}
                      >
                        {service.isActive ? "Active" : "Inactive"}
                      </span>
                    </td>

                    <td>
                      {service.createdAt
                        ? new Date(service.createdAt).toLocaleDateString()
                        : "—"}
                    </td>

                    <td>
                      <div className="admin-services-row-actions">
                        <button
                          type="button"
                          onClick={() => openDetailsModal(service)}
                        >
                          View
                        </button>

                        <button
                          type="button"
                          onClick={() => openEditModal(service)}
                        >
                          Edit
                        </button>

                        <button
                          type="button"
                          className={
                            service.isActive
                              ? "admin-services-deactivate"
                              : "admin-services-activate"
                          }
                          disabled={statusUpdatingId === service.serviceId}
                          onClick={() => handleStatusChange(service)}
                        >
                          {statusUpdatingId === service.serviceId
                            ? "Updating..."
                            : service.isActive
                              ? "Deactivate"
                              : "Activate"}
                        </button>

                        <button
                          type="button"
                          className="admin-services-delete"
                          disabled={deletingId === service.serviceId}
                          onClick={() => handleDelete(service)}
                        >
                          {deletingId === service.serviceId
                            ? "Deleting..."
                            : "Delete"}
                        </button>
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}

        {!loading && filteredServices.length > 0 && (
          <div className="admin-services-table-footer">
            Showing {filteredServices.length} of {services.length} services
          </div>
        )}
      </section>

      {modal && (
        <div
          className="admin-services-modal-backdrop"
          onMouseDown={(event) => {
            if (event.target === event.currentTarget) closeModal();
          }}
        >
          <section
            className="admin-services-modal"
            role="dialog"
            aria-modal="true"
            aria-labelledby="admin-services-modal-title"
          >
            <div className="admin-services-modal-header">
              <div>
                <p className="admin-services-eyebrow">
                  {modal === "create"
                    ? "NEW SERVICE"
                    : modal === "edit"
                      ? "UPDATE SERVICE"
                      : "SERVICE INFORMATION"}
                </p>

                <h2 id="admin-services-modal-title">
                  {modal === "create"
                    ? "Create service"
                    : modal === "edit"
                      ? "Edit service"
                      : "Service details"}
                </h2>
              </div>

              <button
                type="button"
                className="admin-services-modal-close"
                onClick={closeModal}
                disabled={saving}
                aria-label="Close modal"
              >
                ×
              </button>
            </div>

            {actionError && (
              <div className="admin-services-alert admin-services-alert-error">
                {actionError}
              </div>
            )}

            {modal === "details" ? (
              <div className="admin-services-details">
                {!selectedService ? (
                  <div className="admin-services-state">
                    <div className="admin-services-spinner" />
                    <p>Loading service details...</p>
                  </div>
                ) : (
                  <>
                    <div className="admin-services-detail-heading">
                      <div className="admin-services-avatar large">
                        {selectedService.serviceName.charAt(0).toUpperCase()}
                      </div>

                      <div>
                        <h3>{selectedService.serviceName}</h3>
                        <span
                          className={`admin-services-status ${
                            selectedService.isActive
                              ? "is-active"
                              : "is-inactive"
                          }`}
                        >
                          {selectedService.isActive ? "Active" : "Inactive"}
                        </span>
                      </div>
                    </div>

                    <div className="admin-services-detail-grid">
                      <div>
                        <span>Service ID</span>
                        <strong>{selectedService.serviceId}</strong>
                      </div>

                      <div>
                        <span>Estimated duration</span>
                        <strong>{selectedService.estimatedDuration}</strong>
                      </div>

                      <div className="full-width">
                        <span>Description</span>
                        <strong>
                          {selectedService.description || "No description provided"}
                        </strong>
                      </div>

                      <div>
                        <span>Created</span>
                        <strong>
                          {selectedService.createdAt
                            ? new Date(
                                selectedService.createdAt
                              ).toLocaleDateString()
                            : "Not available"}
                        </strong>
                      </div>
                    </div>
                  </>
                )}

                <div className="admin-services-modal-footer">
                  <button
                    type="button"
                    className="admin-services-secondary-btn"
                    onClick={closeModal}
                  >
                    Close
                  </button>
                </div>
              </div>
            ) : (
              <form onSubmit={handleSubmit} noValidate>
                <div className="admin-services-form-group">
                  <label htmlFor="serviceName">
                    Service name <span>*</span>
                  </label>

                  <input
                    id="serviceName"
                    name="serviceName"
                    type="text"
                    value={form.serviceName}
                    onChange={handleInputChange}
                    placeholder="e.g. Account Opening"
                    maxLength={150}
                    autoFocus
                  />

                  {formErrors.serviceName && (
                    <small className="admin-services-field-error">
                      {formErrors.serviceName}
                    </small>
                  )}
                </div>

                <div className="admin-services-form-group">
                  <label htmlFor="description">Description</label>

                  <textarea
                    id="description"
                    name="description"
                    value={form.description}
                    onChange={handleInputChange}
                    placeholder="Describe what this service offers..."
                    maxLength={500}
                    rows={4}
                  />

                  <div className="admin-services-character-count">
                    {form.description.length}/500
                  </div>

                  {formErrors.description && (
                    <small className="admin-services-field-error">
                      {formErrors.description}
                    </small>
                  )}
                </div>

                <div className="admin-services-form-group">
                  <label htmlFor="estimatedDuration">
                    Estimated duration <span>*</span>
                  </label>

                  <input
                    id="estimatedDuration"
                    name="estimatedDuration"
                    type="number"
                    min="1"
                    step="1"
                    value={form.estimatedDuration}
                    onChange={handleInputChange}
                    placeholder="Enter a positive whole number"
                  />

                  {formErrors.estimatedDuration && (
                    <small className="admin-services-field-error">
                      {formErrors.estimatedDuration}
                    </small>
                  )}
                </div>

                <div className="admin-services-modal-footer">
                  <button
                    type="button"
                    className="admin-services-secondary-btn"
                    onClick={closeModal}
                    disabled={saving}
                  >
                    Cancel
                  </button>

                  <button
                    type="submit"
                    className="admin-services-primary-btn"
                    disabled={saving}
                  >
                    {saving
                      ? "Saving..."
                      : modal === "create"
                        ? "Create service"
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

export default Services;
