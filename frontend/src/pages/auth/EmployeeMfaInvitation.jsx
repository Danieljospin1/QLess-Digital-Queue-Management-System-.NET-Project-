
import { useState } from "react";
import { Link, Navigate, useNavigate } from "react-router-dom";

import { useAuth } from "../../context/AuthContext";
import { useEnrollment } from "../../context/EnrollmentContext";

import "./EmployeeMfaInvitation.css";

export default function EmployeeMfaInvitation() {
  const navigate = useNavigate();

  const { employeeOnboarding } = useAuth();
  const { setEnrollmentToken } = useEnrollment();

  const [invitationKey, setInvitationKey] = useState("");
  const [error, setError] = useState("");

  // Only employees with a valid temporary onboarding state
  // should be able to access this page.
  if (!employeeOnboarding?.onboardingToken) {
    return <Navigate to="/login" replace />;
  }

  function handleSubmit(event) {
    event.preventDefault();
    setError("");

    const key = invitationKey.trim();

    if (!key) {
      setError("Enter the employee invitation key provided by your administrator.");
      return;
    }

    // Keep the invitation key in temporary application memory.
    setEnrollmentToken(key);

    navigate("/employee/mfa-enrollment");
  }

  return (
    <main className="mfa-page">
      <section className="mfa-card">
        <span className="mfa-eyebrow">EMPLOYEE ACCOUNT SETUP</span>

        <h1>Verify your invitation</h1>

        <p className="mfa-intro">
          Your password has been verified. Enter the employee invitation
          key provided by your administrator to continue setting up
          multi-factor authentication.
        </p>

        {employeeOnboarding.user?.email && (
          <p className="invitation-account">
            Account: <strong>{employeeOnboarding.user.email}</strong>
          </p>
        )}

        {error && (
          <div className="mfa-error" role="alert">
            {error}
          </div>
        )}

        <form onSubmit={handleSubmit}>
          <label
            className="mfa-code-label"
            htmlFor="invitationKey"
          >
            Employee invitation key
          </label>

          <input
            id="invitationKey"
            className="invitation-key-input"
            type="text"
            autoComplete="off"
            spellCheck="false"
            value={invitationKey}
            onChange={(event) => setInvitationKey(event.target.value)}
            placeholder="Enter your invitation key"
            required
          />

          <button
            className="mfa-primary-button"
            type="submit"
            disabled={!invitationKey.trim()}
          >
            Continue to MFA setup
          </button>
        </form>

        <p className="mfa-footer">
          Having trouble? <Link to="/login">Return to login</Link>
        </p>
      </section>
    </main>
  );
}
