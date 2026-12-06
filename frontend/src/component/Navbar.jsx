
import { Link, NavLink } from "react-router-dom";

export default function Navbar() {
  return (
    <header className="navbar">
      <Link to="/" className="brand">
        <span className="brand-icon">Q</span>
        <span>QLess</span>
      </Link>

      <nav className="nav-links">
        <NavLink to="/" end>
          Home
        </NavLink>

        <NavLink to="/organizations">
          Organizations
        </NavLink>

        <NavLink to="/about">
          About
        </NavLink>
      </nav>

      <div className="nav-actions">
        <Link
          to="/register/customer"
          className="customer-register-link"
        >
          Create account
        </Link>

        <Link to="/login" className="login-link">
          Login
        </Link>

        <Link to="/register" className="register-button">
          Register organization
        </Link>
      </div>
    </header>
  );
}
