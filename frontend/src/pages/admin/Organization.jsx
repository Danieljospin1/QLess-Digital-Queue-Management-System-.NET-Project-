import { useCallback, useEffect, useState } from "react";
import organizationService from "../../services/admin/organizationService";
import "./Organization.css";

const emptyForm = {
  organizationName: "",
  email: "",
  phoneNumber: "",
  address: "",
  timeZoneId: "Africa/Kigali",
};

function getField(object, camelCase, pascalCase) {
  return object?.[camelCase] ?? object?.[pascalCase] ?? null;
}

function normalizeOrganization(organization) {
  return {
    organizationId: getField(organization, "organizationId", "OrganizationId"),
    organizationName:
      getField(organization, "organizationName", "OrganizationName") ?? "",
    email: getField(organization, "email", "Email") ?? "",
    phoneNumber: getField(organization, "phoneNumber", "PhoneNumber") ?? "",
    address: getField(organization, "address", "Address") ?? "",
    timeZoneId:
      getField(organization, "timeZoneId", "TimeZoneId") ?? "Africa/Kigali",
    createdAt: getField(organization, "createdAt", "CreatedAt"),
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

function formatDate(value) {
  if (!value) return "—";

  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? value : date.toLocaleDateString();
}

function Organization() {
  const [organization, setOrganization] = useState(null);
  const [form, setForm] = useState(emptyForm);
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [pageError, setPageError] = useState("");
  const [formError, setFormError] = useState("");
  const [successMessage, setSuccessMessage] = useState("");

  const loadOrganization = useCallback(async () => {
    setLoading(true);
    setPageError("");

    try {
      const response = await organizationService.getDetails();
      const details = normalizeOrganization(response);

      setOrganization(details);
      setForm({
        organizationName: details.organizationName,
        email: details.email,
        phoneNumber: details.phoneNumber,
        address: details.address,
        timeZoneId: details.timeZoneId,
      });
    } catch (error) {
      setPageError(getErrorMessage(error));
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    loadOrganization();
  }, [loadOrganization]);

  function handleInputChange(event) {
    const { name, value } = event.target;

    setForm((previous) => ({ ...previous, [name]: value }));
    setFormError("");
    setSuccessMessage("");
  }

  function validateForm() {
    const organizationName = form.organizationName.trim();
    const email = form.email.trim();
    const phoneNumber = form.phoneNumber.trim();
    const address = form.address.trim();
    const timeZoneId = form.timeZoneId.trim();

    if (organizationName.length < 2 || organizationName.length > 150) {
      return "Organization name must contain 2–150 characters.";
    }

    if (!email || email.length > 150 || !/^\S+@\S+\.\S+$/.test(email)) {
      return "Enter a valid email address.";
    }

    if (phoneNumber.length > 20) {
      return "Phone number cannot exceed 20 characters.";
    }

    if (address.length > 250) {
      return "Address cannot exceed 250 characters.";
    }

    if (!timeZoneId || timeZoneId.length > 100) {
      return "Timezone is required and cannot exceed 100 characters.";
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
      const response = await organizationService.update({
        organizationName: form.organizationName.trim(),
        email: form.email.trim(),
        phoneNumber: form.phoneNumber.trim() || null,
        address: form.address.trim() || null,
        timeZoneId: form.timeZoneId.trim(),
      });

      setOrganization((previous) => ({
        ...previous,
        organizationName: form.organizationName.trim(),
        email: form.email.trim(),
        phoneNumber: form.phoneNumber.trim(),
        address: form.address.trim(),
        timeZoneId: form.timeZoneId.trim(),
      }));
      setSuccessMessage(
        response?.message ||
          response?.Message ||
          "Organization details updated successfully."
      );
    } catch (error) {
      setFormError(getErrorMessage(error));
    } finally {
      setSaving(false);
    }
  }

  if (loading) {
    return (
      <div className="admin-organization-state">
        <div className="admin-organization-spinner" />
        <p>Loading organization details...</p>
      </div>
    );
  }

  if (pageError) {
    return (
      <div className="admin-organization-state">
        <div className="admin-organization-error-icon">!</div>
        <h2>Organization unavailable</h2>
        <p>{pageError}</p>
        <button type="button" className="admin-organization-button" onClick={loadOrganization}>
          Try again
        </button>
      </div>
    );
  }

  return (
    <section className="admin-organization">
      <header className="admin-organization-header">
        <div>
          <p className="admin-organization-eyebrow">ORGANIZATION MANAGEMENT</p>
          <h1>Organization</h1>
          <p className="admin-organization-subtitle">
            Manage the information customers see about your organization.
          </p>
        </div>
      </header>

      <form className="admin-organization-panel" onSubmit={handleSubmit}>
        <div className="admin-organization-panel-header">
          <div>
            <h2>Organization details</h2>
            <p>These details are used across your customer-facing experience.</p>
          </div>
          {organization?.organizationId && (
            <span className="admin-organization-id">
              ID: {organization.organizationId}
            </span>
          )}
        </div>

        {formError && <div className="admin-organization-alert error">{formError}</div>}
        {successMessage && (
          <div className="admin-organization-alert success">{successMessage}</div>
        )}

        <div className="admin-organization-form-grid">
          <label>
            Organization name
            <input
              name="organizationName"
              value={form.organizationName}
              onChange={handleInputChange}
              maxLength={150}
              required
            />
          </label>

          <label>
            Email address
            <input
              type="email"
              name="email"
              value={form.email}
              onChange={handleInputChange}
              maxLength={150}
              required
            />
          </label>

          <label>
            Phone number
            <input
              name="phoneNumber"
              value={form.phoneNumber}
              onChange={handleInputChange}
              maxLength={20}
            />
          </label>

          <label>
            Timezone
            <input
              name="timeZoneId"
              value={form.timeZoneId}
              onChange={handleInputChange}
              maxLength={100}
              placeholder="Africa/Kigali"
              required
            />
            <span className="admin-organization-hint">Use an IANA timezone ID.</span>
          </label>

          <label className="admin-organization-full-width">
            Address
            <textarea
              name="address"
              value={form.address}
              onChange={handleInputChange}
              maxLength={250}
              rows={3}
            />
          </label>
        </div>

        <div className="admin-organization-footer">
          <span>Created {formatDate(organization?.createdAt)}</span>
          <button type="submit" className="admin-organization-button" disabled={saving}>
            {saving ? "Saving..." : "Save changes"}
          </button>
        </div>
      </form>
    </section>
  );
}

export default Organization;
