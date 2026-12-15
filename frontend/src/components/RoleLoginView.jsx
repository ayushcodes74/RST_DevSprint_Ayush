import { useState } from 'react';
import { api, setStoredToken } from '../api/client';

const PORTAL_CONFIG = {
  Student: {
    badge: 'Student Portal',
    title: 'Student Sign In',
    subtitle: 'Access your assigned examinations, autosaved attempts, and finalized results.',
    placeholder: 'student@examsphere.local',
  },
  Examiner: {
    badge: 'Examiner Portal',
    title: 'Examiner Sign In',
    subtitle: 'Manage your subjects, MCQ questions, examinations, and student results.',
    placeholder: 'examiner@examsphere.local',
  },
  Admin: {
    badge: 'Admin Portal',
    title: 'Admin Sign In',
    subtitle: 'Access system-wide examination oversight, results, and monitoring summaries.',
    placeholder: 'admin@examsphere.local',
  },
};

export default function RoleLoginView({
  expectedRole,
  sessionNotice,
  onAuthenticated,
  onNavigate,
}) {
  const config = PORTAL_CONFIG[expectedRole] || PORTAL_CONFIG.Student;

  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [showPassword, setShowPassword] = useState(false);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState('');

  async function handleSubmit(e) {
    e.preventDefault();
    setError('');

    const trimmedEmail = email.trim();
    if (!trimmedEmail || !password) {
      setError('Please enter both your email address and password.');
      return;
    }

    setLoading(true);
    try {
      const loginResponse = await api.login(trimmedEmail, password);
      setStoredToken(loginResponse.token);

      // Verify the authenticated identity and role from the trusted /api/auth/me endpoint
      const verifiedUser = await api.getMe();

      if (verifiedUser.role !== expectedRole) {
        setStoredToken(null);
        setError(
          `Access denied: This account has the "${verifiedUser.role}" role and cannot sign in through the ${config.badge}.`
        );
        return;
      }

      await onAuthenticated(verifiedUser);
    } catch (err) {
      setStoredToken(null);
      setError(err.message || 'Sign in failed. Please check your credentials.');
    } finally {
      setLoading(false);
    }
  }

  return (
    <main className="auth-shell">
      <section className="auth-card" aria-labelledby="role-login-heading">
        <a
          href="/"
          className="btn btn-link back-home-link"
          onClick={(e) => {
            e.preventDefault();
            onNavigate('/');
          }}
        >
          ← Back to Home
        </a>

        <div>
          <span className="brand-badge">{config.badge}</span>
        </div>

        <h1 id="role-login-heading" className="auth-title">
          {config.title}
        </h1>
        <p className="auth-subtitle">{config.subtitle}</p>

        {sessionNotice && (
          <div className="alert alert-warning" role="status">
            {sessionNotice}
          </div>
        )}

        {error && (
          <div className="alert alert-danger" role="alert">
            {error}
          </div>
        )}

        <form onSubmit={handleSubmit} className="auth-form" noValidate>
          <div className="field">
            <label htmlFor="email">Email Address</label>
            <input
              id="email"
              type="email"
              autoComplete="email"
              placeholder={config.placeholder}
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              disabled={loading}
              required
            />
          </div>

          <div className="field">
            <label htmlFor="password">Password</label>
            <div className="password-input-wrap">
              <input
                id="password"
                type={showPassword ? 'text' : 'password'}
                autoComplete="current-password"
                placeholder="Enter your password"
                value={password}
                onChange={(e) => setPassword(e.target.value)}
                disabled={loading}
                required
              />
              <button
                type="button"
                className="password-toggle"
                onClick={() => setShowPassword((prev) => !prev)}
                aria-label={showPassword ? 'Hide password' : 'Show password'}
                disabled={loading}
              >
                {showPassword ? 'Hide' : 'Show'}
              </button>
            </div>
          </div>

          <button type="submit" className="btn btn-primary btn-full" disabled={loading}>
            {loading ? 'Signing in...' : `Sign In to ${config.badge}`}
          </button>
        </form>

        <div className="portal-switch-links">
          <span>Wrong portal?</span>
          <div className="portal-switch-row">
            {expectedRole !== 'Student' && (
              <button
                type="button"
                className="btn-inline-link"
                onClick={() => onNavigate('/login/student')}
              >
                Student Login
              </button>
            )}
            {expectedRole !== 'Examiner' && (
              <button
                type="button"
                className="btn-inline-link"
                onClick={() => onNavigate('/login/examiner')}
              >
                Examiner Login
              </button>
            )}
            {expectedRole !== 'Admin' && (
              <button
                type="button"
                className="btn-inline-link"
                onClick={() => onNavigate('/login/admin')}
              >
                Admin Login
              </button>
            )}
          </div>
        </div>
      </section>
    </main>
  );
}
