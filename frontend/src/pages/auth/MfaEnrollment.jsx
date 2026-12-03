
import { useState } from "react";
import { Link, Navigate, useNavigate } from "react-router-dom";
import { QRCodeSVG } from "qrcode.react";

import api from "../../api/api";
import { useEnrollment } from "../../context/EnrollmentContext";
import "./MfaEnrollment.css";

export default function MfaEnrollment() {
  const navigate = useNavigate();
  const { enrollmentToken, clearEnrollment } = useEnrollment();

  const [setup, setSetup] = useState(null);
  const [code, setCode] = useState("");
  const [error, setError] = useState("");
  const [loadingSetup, setLoadingSetup] = useState(false);
  const [loadingVerify, setLoadingVerify] = useState(false);

  if (!enrollmentToken) {
    return <Navigate to="/Login" replace />;
  }

  async function loadSetup() {
    setError("");
    setLoadingSetup(true);

    try {
      const response = await api.post("/auth/mfa/enroll", {
        enrollmentToken,
      });

      setSetup(response.data);
    } catch (err) {
      setError(
        err.response?.data?.message ||
          err.response?.data?.title ||
          "Could not start MFA setup. The enrollment token may have expired."
      );
    } finally {
      setLoadingSetup(false);
    }
  }

  async function verifyCode(event) {
    event.preventDefault();
    setError("");

    if (!/^\d{6}$/.test(code)) {
      setError("Enter the six-digit code from your authenticator app.");
      return;
    }

    setLoadingVerify(true);

    try {
      await api.post("/auth/mfa/verify-enrollment", {
        enrollmentToken,
        code,
      });

      clearEnrollment();
      navigate("/login", {
        replace: true,
        state: { message: "MFA setup complete. You can now sign in." },
      });
    } catch (err) {
      setError(
        err.response?.data?.message ||
          err.response?.data?.title ||
          "The code could not be verified. Check the code and try again."
      );
    } finally {
      setLoadingVerify(false);
    }
  }

  return (
    <main className="mfa-page">
      <section className="mfa-card">
        <span className="mfa-eyebrow">SECURE YOUR ADMIN ACCOUNT</span>
        <h1>Set up authenticator MFA</h1>
        <p className="mfa-intro">
          Connect an authenticator app to your administrator account. You
          will need a code from the app when signing in.
        </p>

        {error && (
          <div className="mfa-error" role="alert">
            {error}
          </div>
        )}

        {!setup ? (
          <div className="mfa-start">
            <p>
              Use an authenticator app that supports time-based one-time
              passwords (TOTP), such as Microsoft Authenticator, Google
              Authenticator, or another compatible app.
            </p>

            <button
              type="button"
              className="mfa-primary-button"
              onClick={loadSetup}
              disabled={loadingSetup}
            >
              {loadingSetup ? "Preparing setup..." : "Set up authenticator"}
            </button>
          </div>
        ) : (
          <>
            <div className="mfa-step">
              <span className="mfa-step-number">1</span>
              <div>
                <h2>Scan this QR code</h2>
                <p>
                  Open your authenticator app and scan the code below.
                </p>
              </div>
            </div>

            <div className="mfa-qr">
              {setup.otpauthUri && (
                <QRCodeSVG
                  value={setup.otpauthUri}
                  size={240}
                  level="M"
                  includeMargin
                />
              )}
            </div>

            <details className="mfa-manual">
              <summary>Can’t scan the QR code?</summary>
              <p>Enter this setup key manually in your authenticator app:</p>
              <code>{setup.manualEntryKey}</code>
            </details>

            <div className="mfa-step mfa-verify-step">
              <span className="mfa-step-number">2</span>
              <div>
                <h2>Verify the setup</h2>
                <p>
                  Enter the six-digit code currently shown in your
                  authenticator app.
                </p>
              </div>
            </div>

            <form onSubmit={verifyCode}>
              <label className="mfa-code-label" htmlFor="mfaCode">
                Authenticator code
              </label>

              <input
                id="mfaCode"
                className="mfa-code-input"
                type="text"
                inputMode="numeric"
                autoComplete="one-time-code"
                pattern="[0-9]{6}"
                maxLength={6}
                value={code}
                onChange={(event) =>
                  setCode(event.target.value.replace(/\D/g, "").slice(0, 6))
                }
                placeholder="000000"
                required
              />

              <button
                className="mfa-primary-button"
                type="submit"
                disabled={loadingVerify || code.length !== 6}
              >
                {loadingVerify ? "Verifying..." : "Verify and finish setup"}
              </button>
            </form>

            {setup.expiresInSeconds && (
              <p className="mfa-expiry">
                This setup session expires in about{" "}
                {Math.ceil(setup.expiresInSeconds / 60)} minutes.
              </p>
            )}
          </>
        )}

        <p className="mfa-footer">
          Having trouble? <Link to="/register">Restart registration</Link>
        </p>
      </section>
    </main>
  );
}
