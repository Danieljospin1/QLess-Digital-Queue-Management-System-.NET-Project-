
import { Link } from "react-router-dom";
import PublicDisplayModal from "../../component/PublicDisplayModal";
import "./Home.css";

export default function Home() {
  return (
    <main>
      <section className="hero">
        <div className="hero-content">
          <span className="eyebrow">
            SMARTER QUEUE MANAGEMENT
          </span>

          <h1>
            Your time matters.
            <br />
            <span>Skip the waiting.</span>
          </h1>

          <p>
            QLess makes waiting simpler. Join service queues
            digitally, track your position, and spend less time
            standing in line.
          </p>

          <div className="hero-actions">
            <Link to="/organizations" className="primary-button">
              Explore organizations
            </Link>

            <Link to="/register" className="secondary-button">
              Register your organization
            </Link>
          </div>

          <div className="hero-note">
            <span className="status-dot"></span>
            Simple. Digital. Convenient.
          </div>
        </div>

        <div className="hero-visual">
          <div className="queue-card">
            <div className="queue-card-header">
              <span>YOUR DIGITAL TICKET</span>
              <span className="ticket-status">ACTIVE</span>
            </div>

            <h3>General Service</h3>
            <p className="muted">Organization service queue</p>

            <div className="ticket-number">A024</div>

            <div className="queue-details">
              <div>
                <span className="muted">Your position</span>
                <strong>04</strong>
              </div>
              <div>
                <span className="muted">Estimated wait</span>
                <strong>12 min</strong>
              </div>
            </div>

            <div className="progress-track">
              <div className="progress-value"></div>
            </div>

            <p className="muted ticket-footer">
              An illustrative preview of a digital queue ticket.
            </p>
          </div>
        </div>
      </section>

      <section className="how-section">
        <div className="section-heading">
          <span className="eyebrow">HOW QLESS WORKS</span>
          <h2>Waiting, made simpler.</h2>
          <p>Three simple steps to a better service experience.</p>
        </div>

        <div className="steps-grid">
          <article className="step-card">
            <span className="step-number">01</span>
            <h3>Find a service</h3>
            <p>
              Explore organizations and choose the service you need.
            </p>
          </article>

          <article className="step-card">
            <span className="step-number">02</span>
            <h3>Join the queue</h3>
            <p>
              Log in and join the same digital queue whether
              you are remote or physically present.
            </p>
          </article>

          <article className="step-card">
            <span className="step-number">03</span>
            <h3>Track your turn</h3>
            <p>
              Follow your queue position and estimated waiting time.
            </p>
          </article>
        </div>
      </section>

      <footer className="home-footer">
        <div className="home-footer-content">
          <div className="home-footer-brand">
            <h3>QLess</h3>
            <p>Smarter queue management. Better service experiences.</p>
          </div>

          <div className="home-footer-links">
            <Link to="/organizations">Explore organizations</Link>
            <Link to="/register">Register organization</Link>
            <PublicDisplayModal />
          </div>
        </div>

        <div className="home-footer-bottom">
          <span>© {new Date().getFullYear()} QLess. All rights reserved.</span>
          <span>Simple. Digital. Convenient.</span>
        </div>
      </footer>
    </main>
  );
}
