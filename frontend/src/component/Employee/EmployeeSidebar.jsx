
import { NavLink, useNavigate } from "react-router-dom";
import { useAuth } from "../../context/AuthContext";
import {
  LayoutDashboard,
  ListOrdered,
  History,
  UserRound,
  LogOut,
} from "lucide-react";
import "./EmployeeSidebar.css";

export default function EmployeeSidebar() {
  const { user, signOut } = useAuth();
  const navigate = useNavigate();

  function handleSignOut() {
    signOut();
    navigate("/login", { replace: true });
  }

  const employeeName =
    user?.fullName ?? user?.FullName ?? "Employee";

  const navigationItems = [
    {
      label: "Dashboard",
      path: "/employee/dashboard",
      icon: LayoutDashboard,
      end: true,
    },
    {
      label: "My Queue",
      path: "/employee/queue",
      icon: ListOrdered,
    },
    {
      label: "Queue History",
      path: "/employee/history",
      icon: History,
    },
    {
      label: "My Profile",
      path: "/employee/profile",
      icon: UserRound,
    },
  ];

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
        {navigationItems.map((item) => {
          const Icon = item.icon;

          return (
            <NavLink
              key={item.path}
              to={item.path}
              end={item.end}
            >
              <Icon size={19} strokeWidth={1.8} />
              <span>{item.label}</span>
            </NavLink>
          );
        })}
      </nav>

      <div className="employee-sidebar-bottom">
        <button
          type="button"
          onClick={handleSignOut}
          className="employee-signout"
        >
          <LogOut size={19} />
          <span>Sign out</span>
        </button>
      </div>
    </aside>
  );
}
