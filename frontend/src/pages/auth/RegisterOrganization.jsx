
import { useState } from "react";
import { useNavigate, Link } from "react-router-dom";
import api from "../../api/api";
import { useEnrollment } from "../../context/EnrollmentContext";
import "./RegisterOrganization.css";

const initialForm = {
  organizationName: "",
  organizationEmail: "",
  organizationPhoneNumber: "",
  organizationAddress: "",
  timeZoneId: "Africa/Kigali",
  adminName: "",
  adminEmail: "",
  adminPassword: "",
  confirmPassword: "",
  adminPhoneNumber: "",
};

function getPasswordByteLength(password) {
  return new TextEncoder().encode(password).length;
}

export default function RegisterOrganization() {
  const navigate = useNavigate();
  const { setEnrollmentToken } = useEnrollment();

  const [form, setForm] = useState(initialForm);
  const [error, setError] = useState("");
  const [loading, setLoading] = useState(false);

  function handleChange(event) {
    const { name, value } = event.target;

    setForm((current) => ({
      ...current,
      [name]: value,
    }));
  }

  function validateForm() {
    if (form.adminPassword.length < 12) {
      return "Administrator password must contain at least 12 characters.";
    }

    if (getPasswordByteLength(form.adminPassword) > 72) {
      return "Administrator password must not exceed 72 UTF-8 bytes.";
    }

    if (form.adminPassword !== form.confirmPassword) {
      return "The passwords do not match.";
    }

    return null;
  }

  async function handleSubmit(event) {
    event.preventDefault();
    setError("");

    const validationError = validateForm();

    if (validationError) {
      setError(validationError);
      return;
    }

    setLoading(true);

    const payload = {
      organizationName: form.organizationName.trim(),
      organizationEmail: form.organizationEmail.trim(),
      organizationPhoneNumber:
        form.organizationPhoneNumber.trim() || null,
      organizationAddress:
        form.organizationAddress.trim() || null,
      timeZoneId: form.timeZoneId,
      adminName: form.adminName.trim(),
      adminEmail: form.adminEmail.trim(),
      adminPassword: form.adminPassword,
      adminPhoneNumber: form.adminPhoneNumber.trim() || null,
    };

    try {
      const response = await api.post(
        "/organizations/register",
        payload
      );

      const token = response.data?.enrollmentToken;

      if (!token) {
        throw new Error(
          "Registration succeeded, but the server did not return an MFA enrollment token."
        );
      }

      setEnrollmentToken(token);

      // Remove sensitive form values from component state.
      setForm(initialForm);

      navigate("/register/mfa", { replace: true });
    } catch (err) {
      const serverMessage =
        err.response?.data?.message ||
        err.response?.data?.title ||
        err.message;

      if (err.response?.status === 409) {
        setError(
          serverMessage ||
            "An organization or user with this email already exists."
        );
      } else if (err.response?.status === 400) {
        setError(
          serverMessage ||
            "Some registration details are invalid. Check your entries."
        );
      } else {
        setError(
          serverMessage ||
            "Registration failed. Check your connection and try again."
        );
      }
    } finally {
      setLoading(false);
    }
  }

  return (
    <main className="registration-page">
      <section className="registration-card">
        <div className="registration-heading">
          <span className="registration-eyebrow">
            GET STARTED WITH QLESS
          </span>

          <h1>Register your organization</h1>

          <p>
            Create your organization account and set up its first
            administrator.
          </p>
        </div>

        {error && (
          <div className="registration-error" role="alert">
            {error}
          </div>
        )}

        <form onSubmit={handleSubmit}>
          <div className="form-section">
            <h2>Organization information</h2>

            <div className="form-grid">
              <div className="form-field full-width">
                <label htmlFor="organizationName">
                  Organization name *
                </label>
                <input
                  id="organizationName"
                  name="organizationName"
                  value={form.organizationName}
                  onChange={handleChange}
                  required
                  minLength={2}
                  maxLength={150}
                  placeholder="e.g. Kigali Medical Center"
                />
              </div>

              <div className="form-field">
                <label htmlFor="organizationEmail">
                  Organization email *
                </label>
                <input
                  id="organizationEmail"
                  name="organizationEmail"
                  type="email"
                  value={form.organizationEmail}
                  onChange={handleChange}
                  required
                  maxLength={150}
                  placeholder="contact@example.com"
                />
              </div>

              <div className="form-field">
                <label htmlFor="organizationPhoneNumber">
                  Phone number
                </label>
                <input
                  id="organizationPhoneNumber"
                  name="organizationPhoneNumber"
                  type="tel"
                  value={form.organizationPhoneNumber}
                  onChange={handleChange}
                  maxLength={20}
                  placeholder="+250..."
                />
              </div>

              <div className="form-field full-width">
                <label htmlFor="organizationAddress">
                  Organization address
                </label>
                <input
                  id="organizationAddress"
                  name="organizationAddress"
                  value={form.organizationAddress}
                  onChange={handleChange}
                  maxLength={250}
                  placeholder="City, district, street..."
                />
              </div>

              <div className="form-field full-width">
                <label htmlFor="timeZoneId">Time zone</label>
                <select
                  id="timeZoneId"
                  name="timeZoneId"
                  value={form.timeZoneId}
                  onChange={handleChange}
                >
                  <option value="Africa/Kigali">
                    Africa/Kigali (Rwanda)
                  </option>
                  <option value="Africa/Nairobi">
                    Africa/Nairobi (Kenya)
                  </option>
                  <option value="Africa/Kampala">
                    Africa/Kampala (Uganda)
                  </option>
                  <option value="Africa/Dar_es_Salaam">
                    Africa/Dar_es_Salaam (Tanzania)
                  </option>
                  <option value="UTC">UTC</option>
                </select>
              </div>
            </div>
          </div>

          <div className="form-section">
            <h2>Administrator account</h2>

            <p className="section-description">
              This person will manage the organization's QLess account.
            </p>

            <div className="form-grid">
              <div className="form-field full-width">
                <label htmlFor="adminName">Full name *</label>
                <input
                  id="adminName"
                  name="adminName"
                  value={form.adminName}
                  onChange={handleChange}
                  required
                  minLength={2}
                  maxLength={150}
                  placeholder="Administrator's full name"
                />
              </div>

              <div className="form-field">
                <label htmlFor="adminEmail">
                  Administrator email *
                </label>
                <input
                  id="adminEmail"
                  name="adminEmail"
                  type="email"
                  value={form.adminEmail}
                  onChange={handleChange}
                  required
                  maxLength={150}
                  placeholder="admin@example.com"
                />
              </div>

              <div className="form-field">
                <label htmlFor="adminPhoneNumber">
                  Phone number
                </label>
                <input
                  id="adminPhoneNumber"
                  name="adminPhoneNumber"
                  type="tel"
                  value={form.adminPhoneNumber}
                  onChange={handleChange}
                  maxLength={20}
                  placeholder="+250..."
                />
              </div>

              <div className="form-field">
                <label htmlFor="adminPassword">Password *</label>
                <input
                  id="adminPassword"
                  name="adminPassword"
                  type="password"
                  value={form.adminPassword}
                  onChange={handleChange}
                  required
                  minLength={12}
                  autoComplete="new-password"
                  placeholder="At least 12 characters"
                />
              </div>

              <div className="form-field">
                <label htmlFor="confirmPassword">
                  Confirm password *
                </label>
                <input
                  id="confirmPassword"
                  name="confirmPassword"
                  type="password"
                  value={form.confirmPassword}
                  onChange={handleChange}
                  required
                  minLength={12}
                  autoComplete="new-password"
                  placeholder="Enter password again"
                />
              </div>
            </div>
          </div>

          <div className="registration-notice">
            <strong>Administrator security</strong>
            <p>
              After registration, you will be required to configure
              authenticator-app MFA before accessing the administrator
              account.
            </p>
          </div>

          <button
            className="registration-submit"
            type="submit"
            disabled={loading}
          >
            {loading
              ? "Creating organization..."
              : "Create organization"}
          </button>
        </form>

        <p className="registration-footer">
          Already have an account? <Link to="/login">Sign in</Link>
        </p>
      </section>
    </main>
  );
}
