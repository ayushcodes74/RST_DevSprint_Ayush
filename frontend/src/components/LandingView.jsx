export default function LandingView({ onNavigate, currentUser, onGoToDashboard }) {
  const roleDashboardPath =
    currentUser?.role === 'Student'
      ? '/student/dashboard'
      : currentUser?.role === 'Examiner'
        ? '/examiner/dashboard'
        : currentUser?.role === 'Admin'
          ? '/admin/dashboard'
          : null;

  return (
    <div className="landing-shell">
      <header className="navbar">
        <div className="navbar-inner">
          <a
            href="/"
            className="brand-link"
            onClick={(e) => {
              e.preventDefault();
              onNavigate('/');
            }}
          >
            <span className="brand-dot" />
            ExamSphere
          </a>

          <nav className="landing-nav" aria-label="Primary navigation">
            <a href="#features" className="nav-text-link">
              Features
            </a>
            <a href="#portals" className="nav-text-link">
              Portals
            </a>
            {roleDashboardPath ? (
              <button
                type="button"
                className="btn btn-small btn-primary"
                onClick={() => onGoToDashboard(roleDashboardPath)}
              >
                Go to {currentUser.role} Dashboard
              </button>
            ) : (
              <a href="#portals" className="btn btn-small btn-primary">
                Choose Your Role
              </a>
            )}
          </nav>
        </div>
      </header>

      <main>
        <section className="hero-section">
          <div className="page-container hero-inner">
            <span className="brand-badge">Online Examination &amp; Monitoring</span>
            <h1 className="hero-title">A Smarter Way to Conduct Examinations.</h1>
            <p className="hero-subtitle">
              ExamSphere is a secure, role-based assessment platform built for universities and
              institutes—supporting timed MCQ tests, answer autosave, automated evaluation, and
              browser activity logging.
            </p>
            <div className="hero-actions">
              <a href="#portals" className="btn btn-primary">
                Choose Your Role
              </a>
              <a href="#features" className="btn btn-secondary">
                Explore Features
              </a>
            </div>
          </div>
        </section>

        <section id="portals" className="portals-section" aria-labelledby="portals-heading">
          <div className="page-container">
            <div className="section-heading-center">
              <h2 id="portals-heading">Select Your Portal</h2>
              <p>Sign in through the portal assigned to your ExamSphere role.</p>
            </div>

            <div className="portal-grid">
              <article className="card portal-card">
                <span className="subject-pill">Student</span>
                <h3>Student Portal</h3>
                <p>
                  View assigned examinations, read instructions, complete timed MCQ assessments with
                  autosave, and review your finalized results.
                </p>
                <button
                  type="button"
                  className="btn btn-primary btn-full"
                  onClick={() => onNavigate('/login/student')}
                >
                  Student Login
                </button>
              </article>

              <article className="card portal-card">
                <span className="status-pill status-info">Examiner</span>
                <h3>Examiner Portal</h3>
                <p>
                  Manage subjects and MCQ banks, schedule and publish examinations, assign students,
                  and review results and browser activity logs.
                </p>
                <button
                  type="button"
                  className="btn btn-primary btn-full"
                  onClick={() => onNavigate('/login/examiner')}
                >
                  Examiner Login
                </button>
              </article>

              <article className="card portal-card">
                <span className="status-pill status-warning">Admin</span>
                <h3>Admin Portal</h3>
                <p>
                  Oversee platform examinations, review cross-department results and monitoring
                  summaries, and verify system-wide administrative access.
                </p>
                <button
                  type="button"
                  className="btn btn-primary btn-full"
                  onClick={() => onNavigate('/login/admin')}
                >
                  Admin Login
                </button>
              </article>
            </div>
          </div>
        </section>

        <section id="features" className="features-section" aria-labelledby="features-heading">
          <div className="page-container">
            <div className="section-heading-center">
              <h2 id="features-heading">Platform Capabilities</h2>
              <p>Designed for reliability, server-side integrity, and clarity.</p>
            </div>

            <div className="features-grid">
              <div className="card feature-item">
                <h3>Online Assessments</h3>
                <p>
                  Server-enforced UTC schedules, deadline countdowns, question palettes, and
                  automatic answer persistence across refreshes.
                </p>
              </div>
              <div className="card feature-item">
                <h3>Examination Management</h3>
                <p>
                  Structured subjects, 4-option MCQs with difficulty and marks, total-marks
                  validation, and targeted student assignments.
                </p>
              </div>
              <div className="card feature-item">
                <h3>Instant Results</h3>
                <p>
                  Automated server-side MCQ evaluation with idempotent submission handling,
                  percentage calculation, and pass/fail status.
                </p>
              </div>
              <div className="card feature-item">
                <h3>Secure Role-Based Access</h3>
                <p>
                  JWT authentication with PBKDF2 password hashing, strict role checks, ownership
                  boundaries, and non-blocking activity logging.
                </p>
              </div>
            </div>
          </div>
        </section>
      </main>

      <footer className="landing-footer">
        <div className="page-container footer-inner">
          <span>ExamSphere — Online Examination &amp; Monitoring System</span>
          <span>Built with React, ASP.NET Core &amp; PostgreSQL</span>
        </div>
      </footer>
    </div>
  );
}
