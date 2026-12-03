import { EnrollmentProvider } from "./context/EnrollmentContext";
import { BrowserRouter, Routes, Route } from "react-router-dom";
import Navbar from "./component/Navbar";
import Home from "./pages/public/Home";
import RegisterOrganization from "./pages/auth/RegisterOrganization";
import MfaEnrollment from "./pages/auth/MfaEnrollment";
import { AuthProvider } from "./context/AuthContext";
import Login  from "./pages/public/Login";



function MfaEnrollmentPlaceholder() {
  return (
    <main style={{ padding: "60px 20px", textAlign: "center" }}>
      <h1>Administrator MFA setup</h1>
      <p>Your organization was registered. MFA enrollment is the next step.</p>
    </main>
  );
}

function App() {
  return (
    <AuthProvider>
      <EnrollmentProvider>
        <BrowserRouter>
          <Navbar />

          <Routes>
            <Route path="/" element={<Home />} />
            <Route path="/register" element={<RegisterOrganization />} />
            <Route path="/register/mfa" element={<MfaEnrollment />} />

            <Route path="/login" element={<Login />} />
            {/* <Route path="/organizations" element={<Organizations />} /> */}
            {/* <Route path="/about" element={<About />} /> */}
          </Routes>
        </BrowserRouter>
      </EnrollmentProvider>
    </AuthProvider>
  );
}

export default App;
