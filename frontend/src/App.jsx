import { useCallback, useEffect, useState } from 'react';
import { api, getStoredToken, setStoredToken, setUnauthorizedHandler } from './api/client';
import AdminDashboardView from './components/AdminDashboardView';
import DashboardView from './components/DashboardView';
import ExaminerDashboardView from './components/ExaminerDashboardView';
import ExamRunnerView from './components/ExamRunnerView';
import InstructionsView from './components/InstructionsView';
import LandingView from './components/LandingView';
import ResultView from './components/ResultView';
import RoleLoginView from './components/RoleLoginView';
import './App.css';

const ACTIVE_EXAM_KEY = 'examsphere_active_exam_id';

function getDashboardPathForRole(role) {
  if (role === 'Student') return '/student/dashboard';
  if (role === 'Examiner') return '/examiner/dashboard';
  if (role === 'Admin') return '/admin/dashboard';
  return '/';
}

function normalizePath(pathname) {
  if (!pathname || pathname === '/') return '/';
  return pathname.endsWith('/') ? pathname.slice(0, -1) : pathname;
}

export default function App() {
  const [pathname, setPathname] = useState(() => normalizePath(window.location.pathname));
  const [user, setUser] = useState(null);
  const [authChecking, setAuthChecking] = useState(() => Boolean(getStoredToken()));
  const [sessionNotice, setSessionNotice] = useState('');

  // Student workflow state: 'dashboard' | 'instructions' | 'runner' | 'result'
  const [studentView, setStudentView] = useState('dashboard');
  const [exams, setExams] = useState([]);
  const [results, setResults] = useState([]);
  const [activeAttempts, setActiveAttempts] = useState([]);
  const [dashboardLoading, setDashboardLoading] = useState(false);
  const [dashboardError, setDashboardError] = useState('');
  const [serverOffsetMs, setServerOffsetMs] = useState(0);

  const [selectedExam, setSelectedExam] = useState(null);
  const [currentAttempt, setCurrentAttempt] = useState(null);
  const [currentResult, setCurrentResult] = useState(null);

  const navigate = useCallback((to, { replace = false } = {}) => {
    const target = normalizePath(to);
    if (normalizePath(window.location.pathname) !== target) {
      if (replace) {
        window.history.replaceState({}, '', target);
      } else {
        window.history.pushState({}, '', target);
      }
    }
    setPathname(target);
  }, []);

  useEffect(() => {
    function handlePopState() {
      setPathname(normalizePath(window.location.pathname));
    }
    window.addEventListener('popstate', handlePopState);
    return () => window.removeEventListener('popstate', handlePopState);
  }, []);

  const handleLogout = useCallback(
    (notice = '', redirectPath = '/') => {
      setStoredToken(null);
      try {
        sessionStorage.removeItem(ACTIVE_EXAM_KEY);
      } catch {
        // Ignore storage errors
      }
      setUser(null);
      setExams([]);
      setResults([]);
      setActiveAttempts([]);
      setSelectedExam(null);
      setCurrentAttempt(null);
      setCurrentResult(null);
      setStudentView('dashboard');
      setSessionNotice(notice);
      navigate(redirectPath, { replace: true });
    },
    [navigate]
  );

  useEffect(() => {
    setUnauthorizedHandler(() => {
      const current = normalizePath(window.location.pathname);
      const loginRedirect = current.startsWith('/examiner')
        ? '/login/examiner'
        : current.startsWith('/admin')
          ? '/login/admin'
          : '/login/student';
      handleLogout('Your session has expired or is unauthorized. Please sign in again.', loginRedirect);
    });
  }, [handleLogout]);

  const syncServerClock = useCallback(async () => {
    try {
      const before = Date.now();
      const health = await api.getHealth();
      const after = Date.now();
      if (health?.timestampUtc) {
        const serverMs = new Date(health.timestampUtc).getTime();
        const midpoint = Math.round((before + after) / 2);
        setServerOffsetMs(serverMs - midpoint);
      }
    } catch {
      // Non-fatal if health check fails
    }
  }, []);

  const loadStudentDashboardData = useCallback(async () => {
    setDashboardLoading(true);
    setDashboardError('');

    try {
      const [assignedList, myResults] = await Promise.all([
        api.getAssignedExams(),
        api.getMyResults(),
      ]);
      await syncServerClock();

      setExams(assignedList);
      setResults(myResults);

      const resultExamIds = new Set(myResults.map((r) => r.examinationId));
      const candidateExams = assignedList.filter((e) => !resultExamIds.has(e.id));

      const attemptProbes = await Promise.all(
        candidateExams.map(async (exam) => {
          try {
            return await api.getAttemptByExam(exam.id);
          } catch {
            return null;
          }
        })
      );

      const activeList = attemptProbes.filter((a) => a && a.status === 'InProgress');
      setActiveAttempts(activeList);

      let persistedExamId = null;
      try {
        persistedExamId = sessionStorage.getItem(ACTIVE_EXAM_KEY);
      } catch {
        persistedExamId = null;
      }

      if (persistedExamId) {
        const matchingActive = activeList.find((a) => a.examinationId === persistedExamId);
        if (matchingActive) {
          setCurrentAttempt(matchingActive);
          setStudentView('runner');
        } else {
          try {
            sessionStorage.removeItem(ACTIVE_EXAM_KEY);
          } catch {
            // Ignore
          }
        }
      }
    } catch (err) {
      setDashboardError(err.message || 'Failed to load assigned examinations.');
    } finally {
      setDashboardLoading(false);
    }
  }, [syncServerClock]);

  // Verify existing token on mount
  useEffect(() => {
    const token = getStoredToken();
    if (!token) {
      setAuthChecking(false);
      return;
    }

    let cancelled = false;
    async function verifySession() {
      try {
        const me = await api.getMe();
        if (cancelled) return;
        setUser(me);
        if (me.role === 'Student') {
          await loadStudentDashboardData();
        }
      } catch {
        if (!cancelled) {
          setStoredToken(null);
          setUser(null);
        }
      } finally {
        if (!cancelled) {
          setAuthChecking(false);
        }
      }
    }

    verifySession();
    return () => {
      cancelled = true;
    };
  }, [loadStudentDashboardData]);

  // Enforce route guards on protected paths and redirect already-signed-in users from matching login routes
  useEffect(() => {
    if (authChecking) return;

    if (pathname === '/student/dashboard') {
      if (!user) {
        setSessionNotice('Please sign in to access the Student Portal.');
        navigate('/login/student', { replace: true });
      } else if (user.role !== 'Student') {
        navigate(getDashboardPathForRole(user.role), { replace: true });
      }
      return;
    }

    if (pathname === '/examiner/dashboard') {
      if (!user) {
        setSessionNotice('Please sign in to access the Examiner Portal.');
        navigate('/login/examiner', { replace: true });
      } else if (user.role !== 'Examiner') {
        navigate(getDashboardPathForRole(user.role), { replace: true });
      }
      return;
    }

    if (pathname === '/admin/dashboard') {
      if (!user) {
        setSessionNotice('Please sign in to access the Admin Portal.');
        navigate('/login/admin', { replace: true });
      } else if (user.role !== 'Admin') {
        navigate(getDashboardPathForRole(user.role), { replace: true });
      }
      return;
    }

    if (user) {
      if (pathname === '/login/student' && user.role === 'Student') {
        navigate('/student/dashboard', { replace: true });
      } else if (pathname === '/login/examiner' && user.role === 'Examiner') {
        navigate('/examiner/dashboard', { replace: true });
      } else if (pathname === '/login/admin' && user.role === 'Admin') {
        navigate('/admin/dashboard', { replace: true });
      }
    }
  }, [authChecking, pathname, user, navigate]);

  async function handleAuthenticated(verifiedUser) {
    setSessionNotice('');
    setUser(verifiedUser);
    const targetPath = getDashboardPathForRole(verifiedUser.role);
    navigate(targetPath);

    if (verifiedUser.role === 'Student') {
      await loadStudentDashboardData();
    }
  }

  function handleOpenInstructions(exam) {
    setSelectedExam(exam);
    setStudentView('instructions');
  }

  function handleAttemptReady(attempt) {
    try {
      sessionStorage.setItem(ACTIVE_EXAM_KEY, attempt.examinationId);
    } catch {
      // Ignore storage errors
    }
    setCurrentAttempt(attempt);
    setStudentView('runner');
  }

  async function handleResumeExam(exam, attempt) {
    try {
      const freshAttempt = await api.getAttempt(attempt.id);
      if (freshAttempt.status !== 'InProgress') {
        const res = await api.getAttemptResult(freshAttempt.id);
        handleResultReady(res);
        return;
      }
      setSelectedExam(exam);
      handleAttemptReady(freshAttempt);
    } catch {
      handleOpenInstructions(exam);
    }
  }

  function handleResultReady(result) {
    try {
      sessionStorage.removeItem(ACTIVE_EXAM_KEY);
    } catch {
      // Ignore storage errors
    }
    setCurrentAttempt(null);
    setCurrentResult(result);
    setStudentView('result');
  }

  function handleBackToStudentDashboard() {
    try {
      sessionStorage.removeItem(ACTIVE_EXAM_KEY);
    } catch {
      // Ignore storage errors
    }
    setSelectedExam(null);
    setCurrentAttempt(null);
    setCurrentResult(null);
    setStudentView('dashboard');
    loadStudentDashboardData();
  }

  if (authChecking) {
    return (
      <main className="auth-shell">
        <div className="card loading-session">
          <div className="brand-badge">ExamSphere</div>
          <p>Verifying your session...</p>
        </div>
      </main>
    );
  }

  if (pathname === '/login/student') {
    return (
      <RoleLoginView
        expectedRole="Student"
        sessionNotice={sessionNotice}
        onAuthenticated={handleAuthenticated}
        onNavigate={(to) => {
          setSessionNotice('');
          navigate(to);
        }}
      />
    );
  }

  if (pathname === '/login/examiner') {
    return (
      <RoleLoginView
        expectedRole="Examiner"
        sessionNotice={sessionNotice}
        onAuthenticated={handleAuthenticated}
        onNavigate={(to) => {
          setSessionNotice('');
          navigate(to);
        }}
      />
    );
  }

  if (pathname === '/login/admin') {
    return (
      <RoleLoginView
        expectedRole="Admin"
        sessionNotice={sessionNotice}
        onAuthenticated={handleAuthenticated}
        onNavigate={(to) => {
          setSessionNotice('');
          navigate(to);
        }}
      />
    );
  }

  const isProtectedRoute =
    pathname === '/student/dashboard' ||
    pathname === '/examiner/dashboard' ||
    pathname === '/admin/dashboard';

  if (!isProtectedRoute || !user) {
    return (
      <LandingView
        currentUser={user}
        onNavigate={(to) => {
          setSessionNotice('');
          navigate(to);
        }}
        onGoToDashboard={(path) => navigate(path)}
      />
    );
  }

  const existingAttemptForSelected = selectedExam
    ? activeAttempts.find((a) => a.examinationId === selectedExam.id) || null
    : null;

  return (
    <div className="app-shell">
      <nav className="navbar">
        <div className="navbar-inner">
          <button
            type="button"
            className="brand-link"
            onClick={
              user.role === 'Student' && studentView === 'runner'
                ? undefined
                : () => navigate('/')
            }
          >
            <span className="brand-dot" />
            ExamSphere
          </button>

          <div className="navbar-user">
            <span className="status-pill status-neutral">{user.role}</span>
            <div className="user-info">
              <span className="user-name">{user.fullName}</span>
              <span className="user-role">{user.email}</span>
            </div>
            <button
              type="button"
              className="btn btn-small btn-secondary"
              onClick={() => handleLogout('', '/')}
            >
              Sign Out
            </button>
          </div>
        </div>
      </nav>

      <main className="main-content">
        {pathname === '/student/dashboard' && user.role === 'Student' && (
          <>
            {studentView === 'dashboard' && (
              <DashboardView
                exams={exams}
                results={results}
                activeAttempts={activeAttempts}
                serverOffsetMs={serverOffsetMs}
                loading={dashboardLoading}
                error={dashboardError}
                onRefresh={loadStudentDashboardData}
                onOpenInstructions={handleOpenInstructions}
                onResumeExam={handleResumeExam}
                onViewResult={handleResultReady}
              />
            )}

            {studentView === 'instructions' && selectedExam && (
              <InstructionsView
                exam={selectedExam}
                existingAttempt={existingAttemptForSelected}
                onBack={handleBackToStudentDashboard}
                onAttemptReady={handleAttemptReady}
                onResultReady={handleResultReady}
              />
            )}

            {studentView === 'runner' && currentAttempt && (
              <ExamRunnerView
                initialAttempt={currentAttempt}
                initialServerOffsetMs={serverOffsetMs}
                onSubmitted={handleResultReady}
                onExitToDashboard={handleBackToStudentDashboard}
              />
            )}

            {studentView === 'result' && currentResult && (
              <ResultView result={currentResult} onBackToDashboard={handleBackToStudentDashboard} />
            )}
          </>
        )}

        {pathname === '/examiner/dashboard' && user.role === 'Examiner' && (
          <ExaminerDashboardView />
        )}

        {pathname === '/admin/dashboard' && user.role === 'Admin' && (
          <AdminDashboardView currentUser={user} />
        )}
      </main>
    </div>
  );
}
