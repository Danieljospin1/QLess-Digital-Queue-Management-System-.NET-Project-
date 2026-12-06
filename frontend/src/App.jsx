
import { EnrollmentProvider } from "./context/EnrollmentContext";
import { BrowserRouter, Routes, Route } from "react-router-dom";
import EmployeeMfaInvitation from "./pages/auth/EmployeeMfaInvitation";
import { AuthProvider } from "./context/AuthContext";

import Navbar from "./component/Navbar";
import Home from "./pages/public/Home";
import Login from "./pages/public/Login";
import RegisterOrganization from "./pages/auth/RegisterOrganization";
import MfaEnrollment from "./pages/auth/MfaEnrollment";
import RegisterCustomer from "./pages/public/RegisterCustomer";

function App() {
  return (
    <AuthProvider>
      <EnrollmentProvider>
        <BrowserRouter>
          <Navbar />

          <Routes>
            <Route path="/" element={<Home />} />

            <Route path="/register" element={<RegisterOrganization />} />
            <Route
              path="/register/customer"
              element={<RegisterCustomer />}
            />
            <Route path="/register/mfa" element={<MfaEnrollment />} />

            <Route path="/login" element={<Login />} />
            <Route
              path="/employee/mfa-invitation"
              element={<EmployeeMfaInvitation />}
            />

            <Route
              path="/employee/mfa-enrollment"
              element={<MfaEnrollment employee />}
            />

          </Routes>
        </BrowserRouter>
      </EnrollmentProvider>
    </AuthProvider>
  );
}

export default App;
