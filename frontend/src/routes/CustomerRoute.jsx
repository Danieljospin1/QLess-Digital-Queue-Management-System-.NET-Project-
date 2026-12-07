
import { Navigate, Outlet, useLocation } from "react-router-dom";
import { useAuth } from "../context/AuthContext";

export default function CustomerRoute() {
  const { user, accessToken } = useAuth();
  const location = useLocation();

  // Require authentication
  if (!accessToken || !user) {
    return (
      <Navigate
        to="/login"
        replace
        state={{ from: location }}
      />
    );
  }

  // Require CUSTOMER role
  const role = String(user.role ?? user.Role ?? "").toUpperCase();

  if (role !== "CUSTOMER") {
    return <Navigate to="/" replace />;
  }

  return <Outlet />;
}
