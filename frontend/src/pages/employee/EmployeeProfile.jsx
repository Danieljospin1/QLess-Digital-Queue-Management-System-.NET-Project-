import { useCallback, useEffect, useState } from "react";
import {
  Building2,
  KeyRound,
  Mail,
  MapPin,
  MonitorSmartphone,
  Phone,
  ShieldCheck,
  ShieldAlert,
} from "lucide-react";
import { useAuth } from "../../context/AuthContext";
import employeeService from "../../services/employeeService";
import "./EmployeeDashboard.css";
import "./EmployeeProfile.css";

const MIN_PASSWORD_LENGTH = 12;

// Handles both { message } bodies from the controllers and
// ASP.NET Core validation problem details ({ errors: {...} }).
function getErrorMessage(err, fallback) {
  const data = err.response?.data;

  if (data?.message) return data.message;

  if (data?.errors) {
    const firstError = Object.values(data.errors).flat()[0];
    if (firstError) return firstError;
  }

  return fallback;
}

function formatDate(value) {
  if (!value) return "—";

  // The API stores UTC timestamps without a zone suffix.
  const isoValue = /[zZ]|[+-]\d{2}:\d{2}$/.test(value)
    ? value
    : `${value}Z`;

  return new Date(isoValue).toLocaleDateString(undefined, {
    year: "numeric",
    month: "long",
    day: "numeric",
  });
}

function getInitials(name) {
  return (name ?? "E")
    .split(" ")
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => part.charAt(0).toUpperCase())
    .join("");
}

function DetailRow({ icon: Icon, label, value }) {
  return (
    <div className="employee-profile-detail">
      <Icon size={17} strokeWidth={1.8} />
      <div>
        <span>{label}</span>
        <strong>{value || "Not provided"}</strong>
      </div>
    </div>
  );
}

function StatusPill({ active, activeLabel = "Active", inactiveLabel = "Inactive" }) {
  return (
    <span className={`employee-profile-pill ${active ? "active" : "inactive"}`}>
      {active ? activeLabel : inactiveLabel}
    </span>
  );
}

export default function EmployeeProfile() {
  const { updateUser } = useAuth();

  const [profile, setProfile] = useState(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");

  const [isEditing, setIsEditing] = useState(false);
  const [detailsForm, setDetailsForm] = useState({ fullName: "", phoneNumber: "" });
  const [detailsSaving, setDetailsSaving] = useState(false);
  const [detailsMessage, setDetailsMessage] = useState(null);

  const [passwordForm, setPasswordForm] = useState({
    currentPassword: "",
    newPassword: "",
    confirmPassword: "",
  });
  const [passwordSaving, setPasswordSaving] = useState(false);
  const [passwordMessage, setPasswordMessage] = useState(null);

  const loadProfile = useCallback(async () => {
    setLoading(true);
    setError("");

    try {
      const data = await employeeService.getProfile();
      setProfile(data);
    } catch (err) {
      setError(getErrorMessage(err, "Unable to load your profile. Please try again."));
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    loadProfile();
  }, [loadProfile]);

  function startEditing() {
    setDetailsForm({
      fullName: profile.fullName ?? "",
      phoneNumber: profile.phoneNumber ?? "",
    });
    setDetailsMessage(null);
    setIsEditing(true);
  }

  function cancelEditing() {
    setIsEditing(false);
    setDetailsMessage(null);
  }

  async function handleDetailsSubmit(event) {
    event.preventDefault();

    const fullName = detailsForm.fullName.trim();
    const phoneNumber = detailsForm.phoneNumber.trim();

    if (fullName.length < 2) {
      setDetailsMessage({
        type: "error",
        text: "Full name must contain at least 2 characters.",
      });
      return;
    }

    setDetailsSaving(true);
    setDetailsMessage(null);

    try {
      const result = await employeeService.updateProfile({ fullName, phoneNumber });

      setProfile((current) => ({
        ...current,
        fullName: result.fullName ?? fullName,
        phoneNumber: result.phoneNumber ?? (phoneNumber || null),
      }));

      updateUser({ fullName: result.fullName ?? fullName });

      setIsEditing(false);
      setDetailsMessage({ type: "success", text: result.message ?? "Profile updated." });
    } catch (err) {
      setDetailsMessage({
        type: "error",
        text: getErrorMessage(err, "Unable to update your profile."),
      });
    } finally {
      setDetailsSaving(false);
    }
  }

  async function handlePasswordSubmit(event) {
    event.preventDefault();

    const { currentPassword, newPassword, confirmPassword } = passwordForm;

    if (newPassword.length < MIN_PASSWORD_LENGTH) {
      setPasswordMessage({
        type: "error",
        text: `The new password must contain at least ${MIN_PASSWORD_LENGTH} characters.`,
      });
      return;
    }

    if (newPassword !== confirmPassword) {
      setPasswordMessage({ type: "error", text: "The new passwords do not match." });
      return;
    }

    if (newPassword === currentPassword) {
      setPasswordMessage({
        type: "error",
        text: "The new password must be different from the current password.",
      });
      return;
    }

    setPasswordSaving(true);
    setPasswordMessage(null);

    try {
      const result = await employeeService.changePassword({ currentPassword, newPassword });

      setPasswordForm({ currentPassword: "", newPassword: "", confirmPassword: "" });
      setPasswordMessage({ type: "success", text: result.message ?? "Password changed." });
    } catch (err) {
      setPasswordMessage({
        type: "error",
        text: getErrorMessage(err, "Unable to change your password."),
      });
    } finally {
      setPasswordSaving(false);
    }
  }

  function handlePasswordChange(event) {
    const { name, value } = event.target;
    setPasswordForm((current) => ({ ...current, [name]: value }));
  }

  if (loading) {
    return <div className="employee-loading">Loading your profile...</div>;
  }

  if (error) {
    return (
      <div className="employee-error">
        <p>{error}</p>
        <button onClick={loadProfile}>Try again</button>
      </div>
    );
  }

  const counterLabel = profile.counterName
    ? `${profile.counterName}${profile.counterNumber != null ? ` (No. ${profile.counterNumber})` : ""}`
    : null;

  return (
    <div className="employee-dashboard employee-profile">
      <div className="employee-page-heading">
        <div>
          <span className="employee-eyebrow">EMPLOYEE WORKSPACE</span>
          <h1>My Profile</h1>
          <p>Your personal details, work assignment and account security.</p>
        </div>

        <button className="employee-refresh-button" onClick={loadProfile}>
          Refresh
        </button>
      </div>

      <section className="employee-welcome-card employee-profile-hero">
        <div className="employee-profile-identity">
          <div className="employee-profile-avatar">{getInitials(profile.fullName)}</div>

          <div>
            <span>{profile.organizationName?.toUpperCase()}</span>
            <h2>{profile.fullName}</h2>
            <p>Member since {formatDate(profile.createdAt)}</p>
          </div>
        </div>

        <div className="employee-role-label">{profile.role}</div>
      </section>

      <div className="employee-profile-grid">
        {/* Personal details */}
        <section className="employee-profile-card">
          <div className="employee-profile-card-heading">
            <h2>Personal details</h2>

            {!isEditing && (
              <button type="button" className="employee-profile-link" onClick={startEditing}>
                Edit
              </button>
            )}
          </div>

          {detailsMessage && (
            <div className={`employee-profile-alert ${detailsMessage.type}`}>
              {detailsMessage.text}
            </div>
          )}

          {isEditing ? (
            <form className="employee-profile-form" onSubmit={handleDetailsSubmit}>
              <label>
                Full name
                <input
                  type="text"
                  value={detailsForm.fullName}
                  maxLength={150}
                  required
                  onChange={(e) =>
                    setDetailsForm((current) => ({ ...current, fullName: e.target.value }))
                  }
                />
              </label>

              <label>
                Phone number
                <input
                  type="tel"
                  value={detailsForm.phoneNumber}
                  maxLength={20}
                  placeholder="+250700000000"
                  onChange={(e) =>
                    setDetailsForm((current) => ({ ...current, phoneNumber: e.target.value }))
                  }
                />
              </label>

              <label>
                Email
                <input type="email" value={profile.email} disabled />
                <small>Your email is your sign-in ID. Ask your administrator to change it.</small>
              </label>

              <div className="employee-profile-actions">
                <button type="button" className="secondary" onClick={cancelEditing} disabled={detailsSaving}>
                  Cancel
                </button>
                <button type="submit" disabled={detailsSaving}>
                  {detailsSaving ? "Saving..." : "Save changes"}
                </button>
              </div>
            </form>
          ) : (
            <div className="employee-profile-details">
              <DetailRow icon={Mail} label="Email" value={profile.email} />
              <DetailRow icon={Phone} label="Phone number" value={profile.phoneNumber} />
            </div>
          )}
        </section>

        {/* Work assignment */}
        <section className="employee-profile-card">
          <div className="employee-profile-card-heading">
            <h2>Work assignment</h2>
            <span>Managed by your administrator</span>
          </div>

          <div className="employee-profile-details">
            <DetailRow icon={Building2} label="Organization" value={profile.organizationName} />

            <div className="employee-profile-detail">
              <MapPin size={17} strokeWidth={1.8} />
              <div>
                <span>Branch</span>
                <strong>
                  {profile.branchName}{" "}
                  <StatusPill active={profile.branchIsActive} />
                </strong>
                {(profile.branchAddress || profile.branchPhoneNumber) && (
                  <small>
                    {[profile.branchAddress, profile.branchPhoneNumber].filter(Boolean).join(" · ")}
                  </small>
                )}
              </div>
            </div>

            <div className="employee-profile-detail">
              <MonitorSmartphone size={17} strokeWidth={1.8} />
              <div>
                <span>Counter</span>
                <strong>
                  {counterLabel ?? "Not assigned"}{" "}
                  {profile.counterId != null && <StatusPill active={profile.counterIsActive} />}
                </strong>
                {profile.counterServiceName && <small>Serves {profile.counterServiceName}</small>}
              </div>
            </div>
          </div>

          <div className="employee-profile-services">
            <span>Assigned services</span>

            {profile.assignedServices?.length ? (
              <ul>
                {profile.assignedServices.map((service) => (
                  <li key={service.serviceId} className={service.isActive ? "" : "inactive"}>
                    {service.serviceName}
                    {!service.isActive && " (inactive)"}
                  </li>
                ))}
              </ul>
            ) : (
              <p>No services have been assigned to you yet.</p>
            )}
          </div>
        </section>

        {/* Security */}
        <section className="employee-profile-card employee-profile-security">
          <div className="employee-profile-card-heading">
            <h2>Security</h2>
          </div>

          <div className={`employee-profile-mfa ${profile.mfaEnabled ? "enabled" : "disabled"}`}>
            {profile.mfaEnabled ? <ShieldCheck size={22} /> : <ShieldAlert size={22} />}
            <div>
              <strong>
                Authenticator app {profile.mfaEnabled ? "enabled" : "not enabled"}
              </strong>
              <small>
                {profile.mfaEnabled
                  ? `Two-step verification active since ${formatDate(profile.mfaEnabledAt)}.`
                  : "Contact your administrator to complete authenticator enrollment."}
              </small>
            </div>
          </div>

          <form className="employee-profile-form" onSubmit={handlePasswordSubmit}>
            <h3>
              <KeyRound size={16} /> Change password
            </h3>

            {passwordMessage && (
              <div className={`employee-profile-alert ${passwordMessage.type}`}>
                {passwordMessage.text}
              </div>
            )}

            <label>
              Current password
              <input
                type="password"
                name="currentPassword"
                autoComplete="current-password"
                value={passwordForm.currentPassword}
                onChange={handlePasswordChange}
                required
              />
            </label>

            <label>
              New password
              <input
                type="password"
                name="newPassword"
                autoComplete="new-password"
                minLength={MIN_PASSWORD_LENGTH}
                maxLength={100}
                value={passwordForm.newPassword}
                onChange={handlePasswordChange}
                required
              />
              <small>At least {MIN_PASSWORD_LENGTH} characters.</small>
            </label>

            <label>
              Confirm new password
              <input
                type="password"
                name="confirmPassword"
                autoComplete="new-password"
                value={passwordForm.confirmPassword}
                onChange={handlePasswordChange}
                required
              />
            </label>

            <div className="employee-profile-actions">
              <button type="submit" disabled={passwordSaving}>
                {passwordSaving ? "Updating..." : "Update password"}
              </button>
            </div>
          </form>
        </section>
      </div>
    </div>
  );
}
