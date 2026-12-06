import { Navigate, Outlet, useLocation } from "react-router-dom";
import { useAuth } from "../context/AuthContext";

export default function EmployeeRoute() {
  const { user, accessToken } = useAuth();
  const location = useLocation();

  if (!accessToken || !user) {
    return (
      <Navigate
        to="/login"
        replace
        state={{ from: location }}
      />
    );
  }

  const role = String(user.role ?? user.Role ?? "").toUpperCase();

  if (role !== "EMPLOYEE") {
    return <Navigate to="/" replace />;
  }

  return <Outlet />;
}