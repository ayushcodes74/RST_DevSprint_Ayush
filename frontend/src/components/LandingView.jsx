import { useEffect, useRef, useState } from 'react';
import { api } from '../api/client';

const FAQ_ITEMS = [
  {
    q: 'How are examination schedules and deadlines enforced?',
    a: 'Start times, end times, and attempt durations are evaluated in UTC on the ASP.NET Core server. Refreshing the browser restores your current attempt without extending the deadline, and overdue attempts are automatically finalized.',
  },
  {
    q: 'What happens if a student loses connection during an exam?',
    a: 'Every selected option is autosaved to PostgreSQL with visible Saving, Saved, and Error indicators. Unsaved selections remain visible with a retry action, and reconnecting restores previously saved answers.',
  },
  {
    q: 'Does browser activity monitoring block answering or submission?',
    a: 'No. Activity monitoring records browser-level events (tab visibility, focus loss, fullscreen exit, copy, paste, and context menu) asynchronously for post-exam review without blocking autosave or submission.',
  },
  {
    q: 'How are MCQ answers graded?',
    a: 'Evaluation runs once inside a server-side database transaction using the stored CorrectOption and question marks. Unanswered questions receive zero marks, and repeated submit requests return the existing finalized result.',
  },
];

function RevealSection({ id, className = '', ariaLabelledBy, children }) {
  const ref = useRef(null);
  const [visible, setVisible] = useState(() => {
    if (typeof window === 'undefined' || typeof IntersectionObserver === 'undefined') {
      return true;
    }
    return false;
  });

  useEffect(() => {
    const el = ref.current;
    if (!el || visible || typeof IntersectionObserver === 'undefined') return undefined;

    const observer = new IntersectionObserver(
      (entries) => {
        if (entries[0]?.isIntersecting) {
          setVisible(true);
          observer.disconnect();
        }
      },
      { threshold: 0.12 }
    );

    observer.observe(el);
    return () => observer.disconnect();
  }, [visible]);

  return (
    <section
      ref={ref}
      id={id}
      aria-labelledby={ariaLabelledBy}
      className={`${className} reveal-on-scroll ${visible ? 'is-visible' : ''}`.trim()}
    >
      {children}
    </section>
  );
}

export default function LandingView({ onNavigate, currentUser, onGoToDashboard }) {
  const [mobileMenuOpen, setMobileMenuOpen] = useState(false);
  const [openFaqIndex, setOpenFaqIndex] = useState(0);
  const [healthStatus, setHealthStatus] = useState(null);

  useEffect(() => {
    let active = true;
    api
      .getHealth()
      .then((res) => {
        if (active && res) {
          setHealthStatus(res);
        }
      })
      .catch(() => {
        if (active) {
          setHealthStatus(null);
        }
      });
    return () => {
      active = false;
    };
  }, []);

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
            <a href="#scheduling" className="nav-text-link">
              Features
            </a>
            <a href="#monitoring" className="nav-text-link">
              Monitoring
            </a>
            <a href="#portals" className="nav-text-link">
              Portals
            </a>
            <a href="#faq" className="nav-text-link">
              FAQ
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
                Sign In
              </a>
            )}
          </nav>

          <button
            type="button"
            className="mobile-menu-btn"
            aria-expanded={mobileMenuOpen}
            aria-label="Toggle navigation menu"
            onClick={() => setMobileMenuOpen((prev) => !prev)}
          >
            {mobileMenuOpen ? 'Close' : 'Menu'}
          </button>
        </div>

        <nav
          className={`mobile-nav-drawer ${mobileMenuOpen ? 'mobile-nav-open' : ''}`}
          aria-label="Mobile navigation"
        >
          <a href="#scheduling" className="nav-text-link" onClick={() => setMobileMenuOpen(false)}>
            Features
          </a>
          <a href="#monitoring" className="nav-text-link" onClick={() => setMobileMenuOpen(false)}>
            Monitoring
          </a>
          <a href="#portals" className="nav-text-link" onClick={() => setMobileMenuOpen(false)}>
            Portals
          </a>
          <a href="#faq" className="nav-text-link" onClick={() => setMobileMenuOpen(false)}>
            FAQ
          </a>
          {roleDashboardPath ? (
            <button
              type="button"
              className="btn btn-small btn-primary"
              onClick={() => {
                setMobileMenuOpen(false);
                onGoToDashboard(roleDashboardPath);
              }}
            >
              Go to {currentUser.role} Dashboard
            </button>
          ) : (
            <a
              href="#portals"
              className="btn btn-small btn-primary"
              onClick={() => setMobileMenuOpen(false)}
            >
              Sign In
            </a>
          )}
        </nav>
      </header>

      <main>
        {/* Hero */}
        <section className="hero-section">
          <div className="page-container">
            <div className="hero-header-centered">
              <span className="brand-badge hero-stagger-1">
                Online Examination &amp; Monitoring Platform
              </span>
              <h1 className="hero-title hero-stagger-2">
                Conduct secure online exams with confidence.
              </h1>
              <p className="hero-subtitle hero-stagger-3">
                ExamSphere brings together structured question banks, UTC-enforced exam windows,
                autosaved student attempts, instant MCQ evaluation, and activity monitoring in one
                clean workspace.
              </p>
              <div className="hero-actions hero-stagger-4">
                <a href="#portals" className="btn btn-primary">
                  Choose Your Portal
                </a>
                <a href="#scheduling" className="btn btn-secondary">
                  Explore Capabilities
                </a>
              </div>
            </div>

            <div className="hero-showcase-wrap hero-stagger-4" aria-label="ExamSphere Workspace Preview">
              <div className="hero-float-badge">
                <span className="status-dot-mint" />
                <span>
                  {healthStatus?.status === 'Healthy'
                    ? `API Healthy (${healthStatus.environment})`
                    : 'Server UTC Enforced'}
                </span>
              </div>

              <div className="showcase-window">
                <div className="showcase-topbar">
                  <div className="showcase-dots" aria-hidden="true">
                    <span />
                    <span />
                    <span />
                  </div>
                  <span>ExamSphere · Workspace Preview</span>
                  <span className="status-pill status-success">Autosave Ready</span>
                </div>

                <div className="showcase-body">
                  <div className="showcase-sidebar" aria-hidden="true">
                    <div className="showcase-nav-item active">Dashboard</div>
                    <div className="showcase-nav-item">My Examinations</div>
                    <div className="showcase-nav-item">Create Examination</div>
                    <div className="showcase-nav-item">Question Bank</div>
                    <div className="showcase-nav-item">Results</div>
                    <div className="showcase-nav-item">Activity Monitoring</div>
                  </div>

                  <div className="showcase-main">
                    <div className="showcase-kpis">
                      <div className="showcase-kpi">
                        <strong>3 Portals</strong>
                        <span>Student, Examiner, Admin</span>
                      </div>
                      <div className="showcase-kpi">
                        <strong>UTC Sync</strong>
                        <span>Server-enforced deadlines</span>
                      </div>
                      <div className="showcase-kpi">
                        <strong>6 Signals</strong>
                        <span>Browser activity events</span>
                      </div>
                    </div>

                    <div className="showcase-exam-row">
                      <div>
                        <strong>Computer Science — Midterm Assessment</strong>
                        <div className="user-role">
                          Duration: 30 min · Passing: 5 / 10 marks · Answers: Autosaved
                        </div>
                        <div className="showcase-progress-track" aria-hidden="true">
                          <div className="showcase-progress-fill" />
                        </div>
                      </div>
                      <span className="status-pill status-success">Published</span>
                    </div>
                  </div>
                </div>
              </div>
            </div>
          </div>
        </section>

        {/* Feature 1: Automated Exam Scheduling */}
        <RevealSection id="scheduling" className="editorial-section editorial-section-lavender" ariaLabelledBy="sched-heading">
          <div className="page-container editorial-grid">
            <div className="editorial-copy">
              <span className="brand-badge">UTC Scheduling</span>
              <h2 id="sched-heading">Automated exam windows and reliable deadline enforcement</h2>
              <p>
                Configure exact start and end windows alongside optional duration limits. ExamSphere
                calculates the effective deadline on the server and automatically finalizes overdue
                attempts even if a student disconnects.
              </p>
              <ul className="editorial-list">
                <li>
                  <span className="editorial-check">✓</span>
                  <span>Blocks attempts before scheduled start or after scheduled end</span>
                </li>
                <li>
                  <span className="editorial-check">✓</span>
                  <span>Browser refresh restores active attempts without extending time</span>
                </li>
                <li>
                  <span className="editorial-check">✓</span>
                  <span>Background sweeper finalizes abandoned attempts automatically</span>
                </li>
              </ul>
            </div>

            <div className="editorial-visual">
              <div className="editorial-card">
                <span className="mini-label">Examination Schedule Preview</span>
                <div className="schedule-preview-rows">
                  <div className="schedule-preview-row">
                    <span>Effective Deadline Rule</span>
                    <span className="subject-pill">min(Start + Duration, End)</span>
                  </div>
                  <div className="schedule-preview-row">
                    <span>Time Source of Truth</span>
                    <span className="status-pill status-success">Server UTC</span>
                  </div>
                  <div className="schedule-preview-row">
                    <span>Overdue Active Attempts</span>
                    <span className="status-pill status-info">AutoSubmitted</span>
                  </div>
                </div>
              </div>
            </div>
          </div>
        </RevealSection>

        {/* Feature 2: Question Bank & Creation */}
        <RevealSection className="editorial-section" ariaLabelledBy="qbank-heading">
          <div className="page-container editorial-grid reversed">
            <div className="editorial-copy">
              <span className="brand-badge">Question Bank</span>
              <h2 id="qbank-heading">Structured MCQ authoring organized by subject</h2>
              <p>
                Examiners organize four-option multiple-choice questions by subject, difficulty, and
                marks. Total exam marks are calculated and validated directly from the selected
                questions.
              </p>
              <ul className="editorial-list">
                <li>
                  <span className="editorial-check">✓</span>
                  <span>Filter and select questions by subject when building exams</span>
                </li>
                <li>
                  <span className="editorial-check">✓</span>
                  <span>Correct options are stored on the server and never sent to students</span>
                </li>
                <li>
                  <span className="editorial-check">✓</span>
                  <span>Ownership checks ensure examiners only manage their own content</span>
                </li>
              </ul>
            </div>

            <div className="editorial-visual">
              <div className="editorial-card">
                <span className="mini-label">Question Bank Item · Medium · 5 Marks</span>
                <strong>Which HTTP status code indicates forbidden access?</strong>
                <div className="mcq-preview-options">
                  <div className="mcq-preview-opt">
                    <span>A. 401 Unauthorized</span>
                  </div>
                  <div className="mcq-preview-opt correct">
                    <span>B. 403 Forbidden</span>
                    <span>Correct Key</span>
                  </div>
                  <div className="mcq-preview-opt">
                    <span>C. 404 Not Found</span>
                  </div>
                  <div className="mcq-preview-opt">
                    <span>D. 409 Conflict</span>
                  </div>
                </div>
              </div>
            </div>
          </div>
        </RevealSection>

        {/* Feature 3: Automatic Evaluation & Results */}
        <RevealSection className="editorial-section editorial-section-lavender" ariaLabelledBy="eval-heading">
          <div className="page-container editorial-grid">
            <div className="editorial-copy">
              <span className="brand-badge">Evaluation &amp; Results</span>
              <h2 id="eval-heading">Transactional MCQ grading with instant, idempotent results</h2>
              <p>
                Submissions are evaluated once on the backend using the exam&apos;s passing marks.
                Unanswered questions receive zero marks, and repeated submissions safely return the
                existing finalized score.
              </p>
              <ul className="editorial-list">
                <li>
                  <span className="editorial-check">✓</span>
                  <span>Obtained marks, percentage, and pass/fail calculated server-side</span>
                </li>
                <li>
                  <span className="editorial-check">✓</span>
                  <span>Students view only their own finalized results</span>
                </li>
                <li>
                  <span className="editorial-check">✓</span>
                  <span>Examiners review results scoped to their authorized exams</span>
                </li>
              </ul>
            </div>

            <div className="editorial-visual">
              <div className="editorial-card">
                <span className="mini-label">Result Summary Preview</span>
                <div className="score-banner" style={{ marginBottom: '0.85rem' }}>
                  <div className="score-primary">
                    <span className="score-number">8 / 10</span>
                    <span className="score-label">Obtained Marks</span>
                  </div>
                  <div className="score-secondary">
                    <span className="score-number">80%</span>
                    <span className="score-label">Passed (Min: 5)</span>
                  </div>
                </div>
                <div className="showcase-progress-track" aria-hidden="true">
                  <div className="showcase-progress-fill" style={{ width: '80%' }} />
                </div>
              </div>
            </div>
          </div>
        </RevealSection>

        {/* Feature 4: Student Experience & Browser Monitoring */}
        <RevealSection id="monitoring" className="editorial-section" ariaLabelledBy="mon-heading">
          <div className="page-container editorial-grid reversed">
            <div className="editorial-copy">
              <span className="brand-badge">Student Experience &amp; Monitoring</span>
              <h2 id="mon-heading">Distraction-free exam runner with non-blocking activity logs</h2>
              <p>
                Students navigate one question at a time with a clear question palette, autosave
                feedback, and a server-reconciled countdown. Meanwhile, browser activity signals are
                logged unobtrusively for examiner review.
              </p>
              <ul className="editorial-list">
                <li>
                  <span className="editorial-check">✓</span>
                  <span>Tracks tab switch, focus blur, fullscreen exit, copy, paste &amp; right-click</span>
                </li>
                <li>
                  <span className="editorial-check">✓</span>
                  <span>Cooldown deduplication and per-attempt rate limits prevent flooding</span>
                </li>
                <li>
                  <span className="editorial-check">✓</span>
                  <span>Monitoring never blocks answer autosave or exam submission</span>
                </li>
              </ul>
            </div>

            <div className="editorial-visual">
              <div className="editorial-card">
                <span className="mini-label">Examiner Activity Log Preview</span>
                <div className="schedule-preview-rows">
                  <div className="schedule-preview-row">
                    <span>TabHidden · Document visibility changed</span>
                    <span className="status-pill status-warning">Logged</span>
                  </div>
                  <div className="schedule-preview-row">
                    <span>FullscreenExit · Left fullscreen mode</span>
                    <span className="status-pill status-warning">Logged</span>
                  </div>
                  <div className="schedule-preview-row">
                    <span>Duplicate within 3s cooldown</span>
                    <span className="status-pill status-neutral">Suppressed</span>
                  </div>
                </div>
              </div>
            </div>
          </div>
        </RevealSection>

        {/* Role Portals */}
        <RevealSection id="portals" className="editorial-section editorial-section-lavender" ariaLabelledBy="portals-heading">
          <div className="page-container">
            <div className="section-heading-center">
              <span className="brand-badge">Role-Based Portals</span>
              <h2 id="portals-heading">Choose your ExamSphere portal</h2>
              <p>Each portal enforces server-side JWT role verification after sign-in.</p>
            </div>

            <div className="portal-grid">
              <article className="card card-interactive portal-card">
                <span className="subject-pill">Student</span>
                <h3>Student Portal</h3>
                <p>
                  View assigned examinations, read instructions, complete timed MCQ tests with
                  autosave, and check your finalized results.
                </p>
                <button
                  type="button"
                  className="btn btn-primary btn-full"
                  onClick={() => onNavigate('/login/student')}
                >
                  Student Login
                </button>
              </article>

              <article className="card card-interactive portal-card">
                <span className="status-pill status-info">Examiner</span>
                <h3>Examiner Portal</h3>
                <p>
                  Manage subjects and MCQ banks, schedule and publish examinations, assign students,
                  and inspect results and activity logs.
                </p>
                <button
                  type="button"
                  className="btn btn-primary btn-full"
                  onClick={() => onNavigate('/login/examiner')}
                >
                  Examiner Login
                </button>
              </article>

              <article className="card card-interactive portal-card">
                <span className="status-pill status-warning">Admin</span>
                <h3>Admin Portal</h3>
                <p>
                  Oversee platform-wide subjects and examinations, verify administrative access, and
                  review authorized examination records.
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
        </RevealSection>

        {/* FAQ */}
        <RevealSection id="faq" className="editorial-section" ariaLabelledBy="faq-heading">
          <div className="page-container">
            <div className="section-heading-center">
              <span className="brand-badge">FAQ</span>
              <h2 id="faq-heading">Frequently asked questions</h2>
              <p>How scheduling, autosave, evaluation, and monitoring work in ExamSphere.</p>
            </div>

            <div className="faq-list">
              {FAQ_ITEMS.map((item, idx) => {
                const isOpen = openFaqIndex === idx;
                return (
                  <div key={item.q} className="faq-item">
                    <button
                      type="button"
                      className="faq-trigger"
                      aria-expanded={isOpen}
                      onClick={() => setOpenFaqIndex(isOpen ? -1 : idx)}
                    >
                      <span>{item.q}</span>
                      <span>{isOpen ? '−' : '+'}</span>
                    </button>
                    {isOpen && <div className="faq-answer">{item.a}</div>}
                  </div>
                );
              })}
            </div>
          </div>
        </RevealSection>
      </main>

      <footer className="landing-footer">
        <div className="page-container footer-inner">
          <span className="brand-link">
            <span className="brand-dot" />
            ExamSphere
          </span>
          <span>Online Examination &amp; Monitoring System · React, ASP.NET Core &amp; PostgreSQL</span>
        </div>
      </footer>
    </div>
  );
}
