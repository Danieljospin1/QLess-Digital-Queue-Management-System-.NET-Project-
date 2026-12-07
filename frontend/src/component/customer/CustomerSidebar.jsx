import { NavLink, useNavigate } from "react-router-dom";
import { useAuth } from "../../context/AuthContext";
import {
  LayoutDashboard,
  Search,
  Ticket,
  History,
  UserRound,
  LogOut,
} from "lucide-react";
import "./CustomerSidebar.css";

export default function CustomerSidebar() {
  const { user, signOut } = useAuth();
  const navigate = useNavigate();

  function handleSignOut() {
    signOut();
    navigate("/login", { replace: true });
  }

  const customerName =
    user?.fullName ?? user?.FullName ?? "Customer";

  const navigationItems = [
    {
      label: "Dashboard",
      path: "/customer/dashboard",
      icon: LayoutDashboard,
      end: true,
    },
    {
      label: "Find a Service",
      path: "/customer/find-service",
      icon: Search,
    },
    {
      label: "My Active Ticket",
      path: "/customer/ticket",
      icon: Ticket,
    },
    {
      label: "Ticket History",
      path: "/customer/history",
      icon: History,
    },
    {
      label: "My Profile",
      path: "/customer/profile",
      icon: UserRound,
    },
  ];

  return (
    <aside className="customer-sidebar">
      <div className="customer-brand">
        <span className="customer-brand-icon">Q</span>
        <span>QLess</span>
      </div>

      <div className="customer-sidebar-profile">
        <div className="customer-avatar">
          {customerName.charAt(0).toUpperCase()}
        </div>

        <div className="customer-profile-info">
          <strong>{customerName}</strong>
          <span>Customer account</span>
        </div>
      </div>

      <div className="customer-nav-label">MENU</div>

      <nav className="customer-nav">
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

      <div className="customer-sidebar-bottom">
        <button
          type="button"
          onClick={handleSignOut}
          className="customer-signout"
        >
          <LogOut size={19} />
          <span>Sign out</span>
        </button>
      </div>
    </aside>
  );
}