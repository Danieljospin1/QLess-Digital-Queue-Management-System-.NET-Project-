
import { EnrollmentProvider } from "./context/EnrollmentContext";
import { BrowserRouter, Routes, Route, Navigate } from "react-router-dom";
import { AuthProvider, useAuth } from "./context/AuthContext";

import Navbar from "./component/Navbar";

import Home from "./pages/public/Home";
import Login from "./pages/public/Login";
import RegisterOrganization from "./pages/auth/RegisterOrganization";
import RegisterCustomer from "./pages/public/RegisterCustomer";
import EmployeeMfaInvitation from "./pages/auth/EmployeeMfaInvitation";
import MfaEnrollment from "./pages/auth/MfaEnrollment";

import AdminRoute from "./routes/AdminRoute";
import AdminLayout from "./layouts/AdminLayout";
import AdminPage from "./pages/admin/AdminPage";
import Branches from "./pages/admin/Branches";
import Services from "./pages/admin/Services";
import Employees from "./pages/admin/Employees";
import Counters from "./pages/admin/Counters";
import Queues from "./pages/admin/Queues";

import EmployeeRoute from "./routes/EmployeeRoute";
import EmployeeLayout from "./layouts/EmployeeLayout";
import EmployeeDashboard from "./pages/employee/EmployeeDashboard";
import EmployeeQueue from "./pages/employee/EmployeeQueue";
import AdminDashboard from "./pages/admin/AdminDashboard";


import CustomerRoute from "./routes/CustomerRoute";
import CustomerLayout from "./layouts/CustomerLayout";
import CustomerDashboard from "./pages/customer/CustomerDashboard";
import FindService from "./pages/customer/FindService";
import QueueInformation from "./pages/customer/QueueInformation";
import CustomerHistory from "./pages/customer/CustomerHistory";
import CustomerActiveTicket from "./pages/customer/CustomerActiveTicket";

import BranchQueueDisplay from "./pages/public/BranchQueueDisplay";

function AppRoutes() {
  const { user, employeeOnboarding } = useAuth();

  // Public navigation is hidden during authenticated sessions
  // and employee MFA onboarding.
  const showPublicNavbar = !user && !employeeOnboarding;

  return (
    <>
      {showPublicNavbar && <Navbar />}

      <Routes>
        {/* Public pages */}
        <Route path="/" element={<Home />} />
        <Route path="/register" element={<RegisterOrganization />} />
        <Route path="/register/customer" element={<RegisterCustomer />} />
        <Route path="/register/mfa" element={<MfaEnrollment />} />
        <Route path="/login" element={<Login />} />
        <Route
  path="/display/:branchId"
  element={<BranchQueueDisplay />}
/>

        {/* Employee onboarding */}
        <Route
          path="/employee/mfa-invitation"
          element={<EmployeeMfaInvitation />}
        />
        <Route
          path="/employee/mfa-enrollment"
          element={<MfaEnrollment employee />}
        />

        {/* Protected administrator area */}
        <Route element={<AdminRoute />}>
          <Route path="/admin" element={<AdminLayout />}>
            <Route
              index
              element={<Navigate to="/admin/dashboard" replace />}
            />

            <Route path="dashboard" element={<AdminDashboard />} />

            <Route
              path="organization"
              element={
                <AdminPage
                  title="Organization"
                  description="Manage your organization information."
                />
              }
            />

            <Route path="branches" element={<Branches />} />

            <Route path="services" element={<Services />} />

            <Route path="employees" element={<Employees />} />

            <Route path="counters" element={<Counters />} />

            <Route path="queues" element={<Queues />} />

            <Route
              path="profile"
              element={
                <AdminPage
                  title="My profile"
                  description="View and update your administrator profile."
                />
              }
            />

            <Route
              path="security"
              element={
                <AdminPage
                  title="Security"
                  description="Manage your account security and authentication."
                />
              }
            />
          </Route>
        </Route>

        {/* Protected employee area */}
        <Route element={<EmployeeRoute />}>
          <Route path="/employee" element={<EmployeeLayout />}>
            <Route
              index
              element={<Navigate to="/employee/dashboard" replace />}
            />

            <Route
              path="dashboard"
              element={<EmployeeDashboard />}
            />

            <Route
              path="queue"
              element={<EmployeeQueue />}
            />

            <Route
              path="history"
              element={
                <div>
                  <h1>Queue History</h1>
                  <p>Employee queue history will be implemented after its API endpoint is available.</p>
                </div>
              }
            />

            <Route
              path="profile"
              element={
                <div>
                  <h1>My Profile</h1>
                  <p>Employee profile details will be implemented after we verify the profile API.</p>
                </div>
              }
            />
          </Route>
        </Route>

        {/* Protected customer area */}
        <Route element={<CustomerRoute />}>
          <Route path="/customer" element={<CustomerLayout />}>
            <Route
              index
              element={<Navigate to="/customer/dashboard" replace />}
            />

            <Route
              path="dashboard"
              element={<CustomerDashboard />}
            />
            <Route path="find-service" element={<FindService />} />
            <Route
              path="queue-info"
              element={<QueueInformation />}
            />
            <Route path="history" element={<CustomerHistory />} />
            <Route path="ticket" element={<CustomerActiveTicket />} />
          </Route>
        </Route>

        {/* Unknown routes */}
        <Route path="*" element={<Navigate to="/" replace />} />
      </Routes>
    </>
  );
}

function App() {
  return (
    <AuthProvider>
      <EnrollmentProvider>
        <BrowserRouter>
          <AppRoutes />
        </BrowserRouter>
      </EnrollmentProvider>
    </AuthProvider>
  );
}

export default App;
