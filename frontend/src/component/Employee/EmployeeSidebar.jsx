import { NavLink, useNavigate } from "react-router-dom";
import { useAuth } from "../../context/AuthContext";
import "./EmployeeSidebar.css";

export default function EmployeeSidebar() {
  const { user, signOut } = useAuth();
  const navigate = useNavigate();

  function handleSignOut() {
    signOut();
    navigate("/login", { replace: true });
  }

  const employeeName = user?.fullName ?? user?.FullName ?? "Employee";

  return (
    <aside className="employee-sidebar">
      <div className="employee-brand">
        <span className="employee-brand-icon">Q</span>
        <span>QLess</span>
      </div>

      <div className="employee-sidebar-profile">
        <div className="employee-avatar">
          {employeeName.charAt(0).toUpperCase()}
        </div>

        <div>
          <strong>{employeeName}</strong>
          <span>Employee workspace</span>
        </div>
      </div>

      <div className="employee-nav-label">WORKSPACE</div>

      <nav className="employee-nav">
        <NavLink to="/employee/dashboard">
          <span className="employee-nav-icon">▦</span>
          Dashboard
        </NavLink>

        <NavLink to="/employee/queue">
          <span className="employee-nav-icon">≡</span>
          My Queue
        </NavLink>

        <NavLink to="/employee/history">
          <span className="employee-nav-icon">◷</span>
          Queue History
        </NavLink>

        <NavLink to="/employee/profile">
          <span className="employee-nav-icon">○</span>
          My Profile
        </NavLink>
      </nav>

      <div className="employee-sidebar-bottom">
        <button
          type="button"
          onClick={handleSignOut}
          className="employee-signout"
        >
          <span>↪</span>
          Sign out
        </button>
      </div>
    </aside>
  );
}