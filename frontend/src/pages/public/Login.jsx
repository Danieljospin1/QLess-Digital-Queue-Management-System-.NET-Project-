
import { useState } from "react";
import { Link, useNavigate } from "react-router-dom";

import api from "../../api/api";
import { useAuth } from "../../context/AuthContext";
import "./Login.css";

export default function Login() {
  const navigate = useNavigate();

  const {
    signIn,
    beginEmployeeOnboarding,
    clearEmployeeOnboarding,
  } = useAuth();

  const [step, setStep] = useState("credentials");
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [loginChallengeToken, setLoginChallengeToken] = useState("");
  const [code, setCode] = useState("");
  const [error, setError] = useState("");
  const [loading, setLoading] = useState(false);

  async function submitCredentials(event) {
    event.preventDefault();

    setError("");
    setLoading(true);
    clearEmployeeOnboarding();

    try {
      const response = await api.post("/auth/login", {
        email: email.trim(),
        password,
      });

      const data = response.data;

      // 1. Employee must complete initial MFA enrollment.
      if (data.requiresEnrollment) {
        if (
          !data.onboardingToken ||
          !data.user ||
          data.user.role !== "EMPLOYEE"
        ) {
          throw new Error(
            "The server returned an incomplete employee enrollment response."
          );
        }

        beginEmployeeOnboarding(data);

        navigate("/employee/mfa-invitation", {
          replace: true,
        });

        return;
      }

      // 2. User must verify an existing authenticator setup.
      if (data.requiresMfa) {
        if (!data.loginChallengeToken) {
          throw new Error(
            "The server did not return an MFA challenge."
          );
        }

        setLoginChallengeToken(data.loginChallengeToken);
        setStep("mfa");
        return;
      }

      // 3. Direct login, currently applicable to customers without MFA.
      if (!data.accessToken || !data.user) {
        throw new Error(
          "The server returned an incomplete login response."
        );
      }

      signIn(data);

      navigate(getDestination(data.user.role), {
        replace: true,
      });
    } catch (err) {
      setError(
        err.response?.data?.message ||
          err.response?.data?.title ||
          err.message ||
          "Sign-in failed. Check your email and password."
      );
    } finally {
      setLoading(false);
    }
  }

  async function submitMfaCode(event) {
    event.preventDefault();

    setError("");
    setLoading(true);

    try {
      const response = await api.post("/auth/verify-mfa", {
        loginChallengeToken,
        code,
      });

      const data = response.data;

      if (!data.accessToken || !data.user) {
        throw new Error(
          "The server returned an incomplete login response."
        );
      }

      signIn(data);
      setLoginChallengeToken("");
      setCode("");

      navigate(getDestination(data.user.role), {
        replace: true,
      });
    } catch (err) {
      setError(
        err.response?.data?.message ||
          err.response?.data?.title ||
          "The code could not be verified. Check it and try again."
      );
    } finally {
      setLoading(false);
    }
  }

  function returnToCredentials() {
    setStep("credentials");
    setLoginChallengeToken("");
    setCode("");
    setError("");
  }

  return (
    <main className="login-page">
      <section className="login-card">
        <div className="login-heading">
          <span className="login-eyebrow">QLESS ACCOUNT</span>

          <h1>
            {step === "mfa"
              ? "Verify your sign-in"
              : "Welcome back"}
          </h1>

          <p>
            {step === "mfa"
              ? "Enter the current code from your authenticator app."
              : "Sign in to continue to your QLess account."}
          </p>
        </div>

        {error && (
          <div className="login-error" role="alert">
            {error}
          </div>
        )}

        {step === "credentials" ? (
          <form onSubmit={submitCredentials}>
            <div className="login-field">
              <label htmlFor="email">Email address</label>

              <input
                id="email"
                type="email"
                autoComplete="username"
                value={email}
                onChange={(event) =>
                  setEmail(event.target.value)
                }
                maxLength={150}
                required
                placeholder="you@example.com"
              />
            </div>

            <div className="login-field">
              <label htmlFor="password">Password</label>

              <input
                id="password"
                type="password"
                autoComplete="current-password"
                value={password}
                onChange={(event) =>
                  setPassword(event.target.value)
                }
                required
                placeholder="Enter your password"
              />
            </div>

            <button
              className="login-submit"
              type="submit"
              disabled={loading}
            >
              {loading ? "Signing in..." : "Sign in"}
            </button>
          </form>
        ) : (
          <form onSubmit={submitMfaCode}>
            <div className="login-field">
              <label htmlFor="mfaCode">
                Authenticator code
              </label>

              <input
                id="mfaCode"
                type="text"
                inputMode="numeric"
                autoComplete="one-time-code"
                pattern="[0-9]{6}"
                maxLength={6}
                value={code}
                onChange={(event) =>
                  setCode(
                    event.target.value
                      .replace(/\D/g, "")
                      .slice(0, 6)
                  )
                }
                required
                placeholder="000000"
              />

              <p className="login-help">
                Enter the six-digit code from your authenticator app.
              </p>
            </div>

            <button
              className="login-submit"
              type="submit"
              disabled={loading || code.length !== 6}
            >
              {loading ? "Verifying..." : "Verify and sign in"}
            </button>

            <button
              className="login-secondary"
              type="button"
              onClick={returnToCredentials}
              disabled={loading}
            >
              Back to sign in
            </button>
          </form>
        )}

        {step === "credentials" && (
          <p className="login-footer">
            Registering an organization?{" "}
            <Link to="/register">
              Create an organization account
            </Link>
          </p>
        )}
      </section>
    </main>
  );
}

function getDestination(role) {
  switch (role) {
    case "ADMIN":
      return "/admin";

    case "EMPLOYEE":
      return "/employee";

    case "CUSTOMER":
      return "/customer";

    default:
      return "/";
  }
}
