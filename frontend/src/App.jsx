import { useCallback, useEffect, useState } from 'react';
import { api, getStoredToken, setStoredToken, setUnauthorizedHandler } from './api/client';
import DashboardView from './components/DashboardView';
import ExamRunnerView from './components/ExamRunnerView';
import InstructionsView from './components/InstructionsView';
import LoginView from './components/LoginView';
import ResultView from './components/ResultView';
import './App.css';

const ACTIVE_EXAM_KEY = 'examsphere_active_exam_id';

export default function App() {
  const [user, setUser] = useState(null);
  const [authChecking, setAuthChecking] = useState(() => Boolean(getStoredToken()));
  const [sessionNotice, setSessionNotice] = useState('');

  // view: 'dashboard' | 'instructions' | 'runner' | 'result'
  const [view, setView] = useState('dashboard');
  const [exams, setExams] = useState([]);
  const [results, setResults] = useState([]);
  const [activeAttempts, setActiveAttempts] = useState([]);
  const [dashboardLoading, setDashboardLoading] = useState(false);
  const [dashboardError, setDashboardError] = useState('');
  const [serverOffsetMs, setServerOffsetMs] = useState(0);

  const [selectedExam, setSelectedExam] = useState(null);
  const [currentAttempt, setCurrentAttempt] = useState(null);
  const [currentResult, setCurrentResult] = useState(null);

  const handleLogout = useCallback((notice = '') => {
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
    setView('dashboard');
    setSessionNotice(notice);
  }, []);

  useEffect(() => {
    setUnauthorizedHandler(() => {
      handleLogout('Your session has expired or is unauthorized. Please sign in again.');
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

  const loadDashboardData = useCallback(async () => {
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

      // Restore active runner if page was refreshed mid-exam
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
          setView('runner');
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
          await loadDashboardData();
        }
      } catch {
        if (!cancelled) {
          handleLogout('Your session has expired. Please sign in again.');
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
  }, [handleLogout, loadDashboardData]);

  async function handleLoginSuccess(token, loggedInUser) {
    setStoredToken(token);
    setSessionNotice('');
    setUser(loggedInUser);
    if (loggedInUser.role === 'Student') {
      await loadDashboardData();
    }
  }

  function handleOpenInstructions(exam) {
    setSelectedExam(exam);
    setView('instructions');
  }

  function handleAttemptReady(attempt) {
    try {
      sessionStorage.setItem(ACTIVE_EXAM_KEY, attempt.examinationId);
    } catch {
      // Ignore storage errors
    }
    setCurrentAttempt(attempt);
    setView('runner');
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
    setView('result');
  }

  function handleBackToDashboard() {
    try {
      sessionStorage.removeItem(ACTIVE_EXAM_KEY);
    } catch {
      // Ignore storage errors
    }
    setSelectedExam(null);
    setCurrentAttempt(null);
    setCurrentResult(null);
    setView('dashboard');
    loadDashboardData();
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

  if (!user) {
    return <LoginView onLoginSuccess={handleLoginSuccess} sessionNotice={sessionNotice} />;
  }

  if (user.role !== 'Student') {
    return (
      <main className="auth-shell">
        <section className="auth-card">
          <div className="brand-badge">ExamSphere</div>
          <h1 className="auth-title">Student Portal Only</h1>
          <p className="auth-subtitle">
            You are signed in as <strong>{user.fullName}</strong> ({user.role}). This portal is
            dedicated to Student examinations.
          </p>
          <button
            type="button"
            className="btn btn-primary btn-full"
            onClick={() => handleLogout('')}
          >
            Sign Out
          </button>
        </section>
      </main>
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
            onClick={view === 'runner' ? undefined : handleBackToDashboard}
          >
            <span className="brand-dot" />
            ExamSphere
          </button>

          <div className="navbar-user">
            <div className="user-info">
              <span className="user-name">{user.fullName}</span>
              <span className="user-role">{user.email}</span>
            </div>
            <button
              type="button"
              className="btn btn-small btn-secondary"
              onClick={() => handleLogout('')}
            >
              Sign Out
            </button>
          </div>
        </div>
      </nav>

      <main className="main-content">
        {view === 'dashboard' && (
          <DashboardView
            exams={exams}
            results={results}
            activeAttempts={activeAttempts}
            serverOffsetMs={serverOffsetMs}
            loading={dashboardLoading}
            error={dashboardError}
            onRefresh={loadDashboardData}
            onOpenInstructions={handleOpenInstructions}
            onResumeExam={handleResumeExam}
            onViewResult={handleResultReady}
          />
        )}

        {view === 'instructions' && selectedExam && (
          <InstructionsView
            exam={selectedExam}
            existingAttempt={existingAttemptForSelected}
            onBack={handleBackToDashboard}
            onAttemptReady={handleAttemptReady}
            onResultReady={handleResultReady}
          />
        )}

        {view === 'runner' && currentAttempt && (
          <ExamRunnerView
            initialAttempt={currentAttempt}
            initialServerOffsetMs={serverOffsetMs}
            onSubmitted={handleResultReady}
            onExitToDashboard={handleBackToDashboard}
          />
        )}

        {view === 'result' && currentResult && (
          <ResultView result={currentResult} onBackToDashboard={handleBackToDashboard} />
        )}
      </main>
    </div>
  );
}
