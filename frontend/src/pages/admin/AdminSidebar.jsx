import { NavLink, useNavigate } from "react-router-dom";
import { useAuth } from "../../context/AuthContext";
import "./AdminSidebar.css";

const navigation = [
  {
    label: "Dashboard",
    path: "/admin/dashboard",
    icon: "▦",
  },
  {
    label: "Organization",
    path: "/admin/organization",
    icon: "▤",
  },
  {
    label: "Branches",
    path: "/admin/branches",
    icon: "⌂",
  },
  {
    label: "Services",
    path: "/admin/services",
    icon: "☷",
  },
  {
    label: "Employees",
    path: "/admin/employees",
    icon: "♙",
  },
  {
    label: "Counters",
    path: "/admin/counters",
    icon: "▣",
  },
  {
    label: "Queue monitoring",
    path: "/admin/queues",
    icon: "◷",
  },
];

const accountNavigation = [
  {
    label: "My profile",
    path: "/admin/profile",
    icon: "♙",
  },
  {
    label: "Security",
    path: "/admin/security",
    icon: "◇",
  },
];

export default function AdminSidebar() {
  const { user, signOut } = useAuth();
  const navigate = useNavigate();

  function handleSignOut() {
    signOut();
    navigate("/login", { replace: true });
  }

  const displayName =
    user?.fullName ??
    user?.FullName ??
    user?.name ??
    user?.email ??
    "Administrator";

  return (
    <aside className="admin-sidebar">
      <div className="admin-sidebar-brand">
        <span className="admin-brand-icon">Q</span>

        <div>
          <h2>QLess</h2>
          <span>Administration</span>
        </div>
      </div>

      <div className="admin-sidebar-section">
        <p className="admin-sidebar-heading">WORKSPACE</p>

        <nav className="admin-sidebar-nav">
          {navigation.map((item) => (
            <NavLink
              key={item.path}
              to={item.path}
              className={({ isActive }) =>
                `admin-sidebar-link ${isActive ? "active" : ""}`
              }
            >
              <span className="admin-sidebar-icon">{item.icon}</span>
              <span>{item.label}</span>
            </NavLink>
          ))}
        </nav>
      </div>

      <div className="admin-sidebar-section admin-account-section">
        <p className="admin-sidebar-heading">ACCOUNT</p>

        <nav className="admin-sidebar-nav">
          {accountNavigation.map((item) => (
            <NavLink
              key={item.path}
              to={item.path}
              className={({ isActive }) =>
                `admin-sidebar-link ${isActive ? "active" : ""}`
              }
            >
              <span className="admin-sidebar-icon">{item.icon}</span>
              <span>{item.label}</span>
            </NavLink>
          ))}
        </nav>
      </div>

      <div className="admin-sidebar-footer">
        <div className="admin-user-info">
          <div className="admin-user-avatar">
            {String(displayName).charAt(0).toUpperCase()}
          </div>

          <div className="admin-user-details">
            <strong>{displayName}</strong>
            <span>Administrator</span>
          </div>
        </div>

        <button
          type="button"
          className="admin-signout-button"
          onClick={handleSignOut}
        >
          <span>↪</span>
          Sign out
        </button>
      </div>
    </aside>
  );
}