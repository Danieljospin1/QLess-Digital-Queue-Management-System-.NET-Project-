
import { useState } from "react";
import { Link } from "react-router-dom";
import api from "../../api/api";
import "./RegisterCustomer.css";

const initialForm = {
  fullName: "",
  email: "",
  phoneNumber: "",
  password: "",
  confirmPassword: "",
};

export default function RegisterCustomer() {
  const [form, setForm] = useState(initialForm);
  const [error, setError] = useState("");
  const [success, setSuccess] = useState("");
  const [loading, setLoading] = useState(false);

  function handleChange(event) {
    const { name, value } = event.target;

    setForm((current) => ({
      ...current,
      [name]: value,
    }));

    setError("");
  }

  function validateForm() {
    if (form.fullName.trim().length < 2) {
      return "Full name must contain at least 2 characters.";
    }

    if (form.password.length < 12) {
      return "Password must contain at least 12 characters.";
    }

    if (new TextEncoder().encode(form.password).length > 72) {
      return "Password must not exceed 72 UTF-8 bytes.";
    }

    if (form.password !== form.confirmPassword) {
      return "The passwords do not match.";
    }

    return null;
  }

  async function handleSubmit(event) {
    event.preventDefault();
    setError("");
    setSuccess("");

    const validationError = validateForm();

    if (validationError) {
      setError(validationError);
      return;
    }

    setLoading(true);

    const payload = {
      fullName: form.fullName.trim(),
      email: form.email.trim(),
      phoneNumber: form.phoneNumber.trim() || null,
      password: form.password,
    };

    try {
      const response = await api.post(
        "/auth/register-customer",
        payload
      );

      setForm(initialForm);

      setSuccess(
        response.data?.message ||
          "Your account has been created successfully. You can now sign in."
      );
    } catch (err) {
      const status = err.response?.status;
      const message =
        err.response?.data?.message ||
        err.response?.data?.title;

      if (status === 409) {
        setError(
          message || "An account with this email already exists."
        );
      } else if (status === 400) {
        setError(
          message || "Invalid registration details. Check your information."
        );
      } else {
        setError(
          message || "Registration failed. Please try again."
        );
      }
    } finally {
      setLoading(false);
    }
  }

  return (
    <main className="customer-registration-page">
      <section className="customer-registration-card">

        <div className="customer-registration-heading">
          <span className="customer-registration-eyebrow">
            JOIN QLESS
          </span>

          <h1>Create your account</h1>

          <p>
            Create your customer account to discover services,
            join queues and manage your tickets.
          </p>
        </div>

        {error && (
          <div
            className="customer-registration-message error"
            role="alert"
          >
            {error}
          </div>
        )}

        {success ? (
          <div
            className="customer-registration-success"
            role="status"
          >
            <h2>Account created successfully</h2>

            <p>{success}</p>

            <Link
              to="/login"
              className="customer-registration-submit"
            >
              Continue to sign in
            </Link>
          </div>
        ) : (
          <form onSubmit={handleSubmit}>

            <div className="customer-registration-field">
              <label htmlFor="fullName">
                Full name *
              </label>

              <input
                id="fullName"
                name="fullName"
                type="text"
                autoComplete="name"
                value={form.fullName}
                onChange={handleChange}
                minLength={2}
                maxLength={150}
                required
                placeholder="Enter your full name"
              />
            </div>

            <div className="customer-registration-field">
              <label htmlFor="email">
                Email address *
              </label>

              <input
                id="email"
                name="email"
                type="email"
                autoComplete="email"
                value={form.email}
                onChange={handleChange}
                maxLength={150}
                required
                placeholder="you@example.com"
              />
            </div>

            <div className="customer-registration-field">
              <label htmlFor="phoneNumber">
                Phone number <span>(optional)</span>
              </label>

              <input
                id="phoneNumber"
                name="phoneNumber"
                type="tel"
                autoComplete="tel"
                value={form.phoneNumber}
                onChange={handleChange}
                maxLength={20}
                placeholder="+250..."
              />
            </div>

            <div className="customer-registration-field">
              <label htmlFor="password">
                Password *
              </label>

              <input
                id="password"
                name="password"
                type="password"
                autoComplete="new-password"
                value={form.password}
                onChange={handleChange}
                minLength={12}
                required
                placeholder="At least 12 characters"
              />

              <p className="customer-registration-help">
                Use at least 12 characters.
              </p>
            </div>

            <div className="customer-registration-field">
              <label htmlFor="confirmPassword">
                Confirm password *
              </label>

              <input
                id="confirmPassword"
                name="confirmPassword"
                type="password"
                autoComplete="new-password"
                value={form.confirmPassword}
                onChange={handleChange}
                minLength={12}
                required
                placeholder="Enter your password again"
              />
            </div>

            <button
              className="customer-registration-submit"
              type="submit"
              disabled={loading}
            >
              {loading
                ? "Creating account..."
                : "Create account"}
            </button>

          </form>
        )}

        {!success && (
          <p className="customer-registration-footer">
            Already have an account?{" "}
            <Link to="/login">Sign in</Link>
          </p>
        )}

        <p className="customer-registration-note">
          Registering an organization?{" "}
          <Link to="/register">
            Register your organization
          </Link>
        </p>

      </section>
    </main>
  );
}
