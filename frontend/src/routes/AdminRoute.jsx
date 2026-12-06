import { Navigate, Outlet, useLocation } from "react-router-dom";
import { useAuth } from "../context/AuthContext";

export default function AdminRoute() {
  const { user, accessToken } = useAuth();
  const location = useLocation();

  // No authenticated session.
  if (!accessToken || !user) {
    return (
      <Navigate
        to="/login"
        replace
        state={{ from: location }}
      />
    );
  }

  // Support either role or Role in the API response.
  const role = String(user.role ?? user.Role ?? "").toUpperCase();

  // Only administrators can access admin routes.
  if (role !== "ADMIN") {
    return <Navigate to="/" replace />;
  }

  return <Outlet />;
}