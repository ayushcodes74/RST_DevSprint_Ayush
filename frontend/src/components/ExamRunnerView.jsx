import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { api } from '../api/client';
import { useExamMonitoring } from '../hooks/useExamMonitoring';
import { useWebcamMonitoring } from '../hooks/useWebcamMonitoring';
import { formatCountdown } from '../utils/examUtils';

const OPTION_KEYS = [
  { key: 'A', field: 'optionA' },
  { key: 'B', field: 'optionB' },
  { key: 'C', field: 'optionC' },
  { key: 'D', field: 'optionD' },
];

export default function ExamRunnerView({
  initialAttempt,
  initialServerOffsetMs,
  onSubmitted,
  onExitToDashboard,
}) {
  const [attempt, setAttempt] = useState(initialAttempt);
  const [currentIndex, setCurrentIndex] = useState(0);
  const [selectedAnswers, setSelectedAnswers] = useState(() => {
    const map = {};
    for (const saved of initialAttempt.savedAnswers || []) {
      map[saved.questionId] = saved.selectedOption;
    }
    return map;
  });

  // saveStates: { [questionId]: 'idle' | 'saving' | 'saved' | 'error' }
  const [saveStates, setSaveStates] = useState(() => {
    const map = {};
    for (const saved of initialAttempt.savedAnswers || []) {
      map[saved.questionId] = 'saved';
    }
    return map;
  });
  const [saveError, setSaveError] = useState('');
  const [serverOffsetMs, setServerOffsetMs] = useState(initialServerOffsetMs || 0);
  const [remainingSeconds, setRemainingSeconds] = useState(() => {
    if (!initialAttempt.deadlineUtc) return null;
    const deadlineMs = new Date(initialAttempt.deadlineUtc).getTime();
    return Math.max(0, Math.floor((deadlineMs - (Date.now() + (initialServerOffsetMs || 0))) / 1000));
  });

  const [showConfirmModal, setShowConfirmModal] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const [submitError, setSubmitError] = useState('');
  const [isExpiredLock, setIsExpiredLock] = useState(initialAttempt.status !== 'InProgress');

  const saveSeqRef = useRef({});
  const autoSubmitTriggeredRef = useRef(false);

  const questions = attempt.questions || [];
  const currentQuestion = questions[currentIndex] || null;

  const answeredCount = useMemo(
    () => questions.filter((q) => Boolean(selectedAnswers[q.id])).length,
    [questions, selectedAnswers]
  );
  const unansweredCount = questions.length - answeredCount;
  const hasFailedSaves = Object.values(saveStates).some((s) => s === 'error');
  const hasSavingInProgress = Object.values(saveStates).some((s) => s === 'saving');

  // Reconcile local clock with server UTC every 30s
  useEffect(() => {
    let active = true;
    async function reconcileClock() {
      try {
        const before = Date.now();
        const health = await api.getHealth();
        const after = Date.now();
        if (!active || !health?.timestampUtc) return;
        const serverMs = new Date(health.timestampUtc).getTime();
        const midpoint = Math.round((before + after) / 2);
        setServerOffsetMs(serverMs - midpoint);
      } catch {
        // Ignore transient health-check failure during exam
      }
    }

    const interval = setInterval(reconcileClock, 30000);
    return () => {
      active = false;
      clearInterval(interval);
    };
  }, []);

  const handleFinalizeFromExpiry = useCallback(async () => {
    if (autoSubmitTriggeredRef.current) return;
    autoSubmitTriggeredRef.current = true;
    setIsExpiredLock(true);
    setSubmitting(true);
    setSubmitError('');

    try {
      const result = await api.submitAttempt(attempt.id);
      onSubmitted(result);
    } catch (err) {
      setSubmitError(err.message || 'The attempt deadline expired. Unable to load result.');
      setSubmitting(false);
    }
  }, [attempt.id, onSubmitted]);

  // Countdown tick based on server deadline and reconciled server offset
  useEffect(() => {
    if (!attempt.deadlineUtc) return;

    const deadlineMs = new Date(attempt.deadlineUtc).getTime();

    function updateTimer() {
      const nowServerMs = Date.now() + serverOffsetMs;
      const secs = Math.max(0, Math.floor((deadlineMs - nowServerMs) / 1000));
      setRemainingSeconds(secs);
      if (secs <= 0 && !autoSubmitTriggeredRef.current) {
        handleFinalizeFromExpiry();
      }
    }

    updateTimer();
    const timer = setInterval(updateTimer, 1000);
    return () => clearInterval(timer);
  }, [attempt.deadlineUtc, serverOffsetMs, handleFinalizeFromExpiry]);

  async function persistAnswer(questionId, option) {
    const nextSeq = (saveSeqRef.current[questionId] || 0) + 1;
    saveSeqRef.current[questionId] = nextSeq;

    setSaveError('');
    setSaveStates((prev) => ({ ...prev, [questionId]: 'saving' }));

    try {
      await api.saveAnswer(attempt.id, questionId, option);
      if (saveSeqRef.current[questionId] === nextSeq) {
        setSaveStates((prev) => ({ ...prev, [questionId]: 'saved' }));
      }
    } catch (err) {
      if (saveSeqRef.current[questionId] !== nextSeq) return;

      // If server reports deadline passed, lock and fetch finalized result
      if (err.status === 400 && /deadline/i.test(err.message || '')) {
        setIsExpiredLock(true);
        try {
          const result = await api.getAttemptResult(attempt.id);
          onSubmitted(result);
          return;
        } catch {
          // Fall through to show error
        }
      }

      setSaveStates((prev) => ({ ...prev, [questionId]: 'error' }));
      setSaveError(err.message || 'Failed to save answer. Please retry.');
    }
  }

  function handleSelectOption(option) {
    if (!currentQuestion || isExpiredLock || submitting) return;
    const questionId = currentQuestion.id;

    setSelectedAnswers((prev) => ({ ...prev, [questionId]: option }));
    persistAnswer(questionId, option);
  }

  async function handleRetryFailedSaves() {
    const failedIds = Object.entries(saveStates)
      .filter(([, state]) => state === 'error')
      .map(([qId]) => qId);

    for (const qId of failedIds) {
      const opt = selectedAnswers[qId];
      if (opt) {
        await persistAnswer(qId, opt);
      }
    }
  }

  async function handleReconnectRefresh() {
    setSaveError('');
    try {
      const fresh = await api.getAttempt(attempt.id);
      if (fresh.status !== 'InProgress') {
        const result = await api.getAttemptResult(fresh.id);
        onSubmitted(result);
        return;
      }
      setAttempt(fresh);
      const restored = {};
      const restoredStates = {};
      for (const saved of fresh.savedAnswers || []) {
        restored[saved.questionId] = saved.selectedOption;
        restoredStates[saved.questionId] = 'saved';
      }
      setSelectedAnswers((prev) => ({ ...prev, ...restored }));
      setSaveStates((prev) => ({ ...prev, ...restoredStates }));
    } catch (err) {
      setSaveError(err.message || 'Unable to sync attempt with server.');
    }
  }

  async function handleConfirmSubmit() {
    if (submitting) return;
    setSubmitting(true);
    setSubmitError('');

    try {
      // Flush any failed saves before submitting if still within deadline
      if (hasFailedSaves && !isExpiredLock) {
        await handleRetryFailedSaves();
      }
      const result = await api.submitAttempt(attempt.id);
      setShowConfirmModal(false);
      onSubmitted(result);
    } catch (err) {
      setSubmitError(err.message || 'Submission failed. Please try again.');
      setSubmitting(false);
    }
  }

  const currentSaveState = currentQuestion ? saveStates[currentQuestion.id] || 'idle' : 'idle';
  const isUrgent = remainingSeconds !== null && remainingSeconds <= 120;

  const {
    warningMessage,
    loggedCount,
    isFullscreen,
    enterFullscreen,
    dismissWarning,
    reportEvent,
  } = useExamMonitoring({
    attemptId: attempt.id,
    enabled: attempt.status === 'InProgress' && !isExpiredLock,
  });

  const webcamVideoRef = useRef(null);
  const { cameraState, detectorState, cameraWarning } = useWebcamMonitoring({
    enabled: Boolean(attempt.requireCameraMonitoring) && attempt.status === 'InProgress' && !isExpiredLock,
    videoRef: webcamVideoRef,
    onMonitoringEvent: reportEvent,
  });

  const activeWarning = cameraWarning || warningMessage;

  return (
    <section className="page-container" aria-label="Examination Runner">
      <header className="runner-topbar card">
        <div>
          <span className="subject-pill">{attempt.subjectName}</span>
          <h1 className="runner-title">{attempt.examinationTitle}</h1>
        </div>

        <div className="runner-status-group">
          {!isFullscreen && !isExpiredLock && (
            <button
              type="button"
              className="btn btn-small btn-secondary"
              onClick={enterFullscreen}
            >
              Enter Fullscreen
            </button>
          )}

          <div
            className={`timer-box ${isUrgent ? 'timer-urgent' : ''}`}
            aria-live="polite"
            aria-label="Remaining time"
          >
            <span className="timer-label">Time Left</span>
            <span className="timer-value">{formatCountdown(remainingSeconds)}</span>
          </div>

          <button
            type="button"
            className="btn btn-primary"
            onClick={() => setShowConfirmModal(true)}
            disabled={submitting || isExpiredLock}
          >
            {submitting ? 'Submitting...' : 'Submit Exam'}
          </button>
        </div>
      </header>

      {activeWarning && (
        <div className="alert alert-warning" role="status">
          <span>
            <strong>Monitoring Notice ({loggedCount}):</strong> {activeWarning}
          </span>
          <div className="alert-actions">
            {!isFullscreen && (
              <button
                type="button"
                className="btn btn-small btn-secondary"
                onClick={enterFullscreen}
              >
                Return to Fullscreen
              </button>
            )}
            <button
              type="button"
              className="btn btn-small btn-secondary"
              onClick={dismissWarning}
            >
              Dismiss
            </button>
          </div>
        </div>
      )}

      {(saveError || submitError) && (
        <div className="alert alert-danger" role="alert">
          <span>{saveError || submitError}</span>
          <div className="alert-actions">
            {hasFailedSaves && (
              <button
                type="button"
                className="btn btn-small btn-secondary"
                onClick={handleRetryFailedSaves}
              >
                Retry Save
              </button>
            )}
            <button
              type="button"
              className="btn btn-small btn-secondary"
              onClick={handleReconnectRefresh}
            >
              Sync Attempt
            </button>
          </div>
        </div>
      )}

      {questions.length === 0 ? (
        <div className="card empty-state">
          <p>No questions were found for this examination.</p>
          <button type="button" className="btn btn-secondary" onClick={onExitToDashboard}>
            Back to Dashboard
          </button>
        </div>
      ) : (
        <div className="runner-layout">
          <div className="card question-panel">
            <div className="question-header">
              <span className="question-counter">
                Question {currentIndex + 1} of {questions.length}
              </span>
              <div className="question-badges">
                <span className="meta-chip">{currentQuestion.marks} marks</span>
                <span className="meta-chip">{currentQuestion.difficulty}</span>
                {currentSaveState === 'saving' && (
                  <span className="save-pill save-saving">Saving...</span>
                )}
                {currentSaveState === 'saved' && (
                  <span className="save-pill save-saved">Saved</span>
                )}
                {currentSaveState === 'error' && (
                  <span className="save-pill save-error">Save Error</span>
                )}
              </div>
            </div>

            <h2 className="question-prompt">{currentQuestion.prompt}</h2>

            <div className="options-list" role="radiogroup" aria-label="Answer options">
              {OPTION_KEYS.map(({ key, field }) => {
                const isSelected = selectedAnswers[currentQuestion.id] === key;
                return (
                  <button
                    key={key}
                    type="button"
                    role="radio"
                    aria-checked={isSelected}
                    className={`option-item ${isSelected ? 'option-selected' : ''}`}
                    onClick={() => handleSelectOption(key)}
                    disabled={isExpiredLock || submitting}
                  >
                    <span className="option-letter">{key}</span>
                    <span className="option-text">{currentQuestion[field]}</span>
                  </button>
                );
              })}
            </div>

            <div className="question-nav">
              <button
                type="button"
                className="btn btn-secondary"
                onClick={() => setCurrentIndex((i) => Math.max(0, i - 1))}
                disabled={currentIndex === 0}
              >
                ← Previous
              </button>

              <button
                type="button"
                className="btn btn-secondary"
                onClick={() => setCurrentIndex((i) => Math.min(questions.length - 1, i + 1))}
                disabled={currentIndex === questions.length - 1}
              >
                Next →
              </button>
            </div>
          </div>

          <aside className="card palette-panel" aria-label="Question Palette">
            <h2 className="palette-title">Question Palette</h2>
            <p className="palette-summary">
              {answeredCount} of {questions.length} answered
            </p>

            <div className="palette-grid">
              {questions.map((q, idx) => {
                const isCurrent = idx === currentIndex;
                const isAnswered = Boolean(selectedAnswers[q.id]);
                const hasErr = saveStates[q.id] === 'error';

                return (
                  <button
                    key={q.id}
                    type="button"
                    className={[
                      'palette-btn',
                      isCurrent ? 'palette-current' : '',
                      isAnswered ? 'palette-answered' : 'palette-unanswered',
                      hasErr ? 'palette-error' : '',
                    ]
                      .filter(Boolean)
                      .join(' ')}
                    onClick={() => setCurrentIndex(idx)}
                    aria-label={`Question ${idx + 1}${isAnswered ? ', answered' : ', unanswered'}`}
                  >
                    {idx + 1}
                  </button>
                );
              })}
            </div>

            <div className="palette-legend">
              <span>
                <i className="legend-dot legend-current" /> Current
              </span>
              <span>
                <i className="legend-dot legend-answered" /> Answered
              </span>
              <span>
                <i className="legend-dot legend-unanswered" /> Unanswered
              </span>
            </div>

            {attempt.requireCameraMonitoring && (
              <div className="runner-camera-box">
                <div className="exam-card-top" style={{ marginBottom: '0.45rem' }}>
                  <span className="meta-label" style={{ fontSize: '0.8rem' }}>
                    Local Camera
                  </span>
                  <span
                    className={`status-pill ${
                      cameraState === 'ready' ? 'status-success' : 'status-warning'
                    }`}
                  >
                    {cameraState === 'ready'
                      ? detectorState === 'ready'
                        ? 'Active'
                        : 'Stream On'
                      : cameraState}
                  </span>
                </div>
                <video
                  ref={webcamVideoRef}
                  muted
                  playsInline
                  autoPlay
                  className="camera-preview-mini"
                  aria-label="Exam monitoring webcam preview"
                />
              </div>
            )}
          </aside>
        </div>
      )}

      {showConfirmModal && (
        <div className="modal-backdrop" role="dialog" aria-modal="true" aria-labelledby="submit-modal-title">
          <div className="modal-card">
            <h2 id="submit-modal-title">Submit Examination?</h2>
            <p>
              Once submitted, your answers are locked and evaluated immediately.
            </p>

            <dl className="modal-summary">
              <div>
                <dt>Total Questions</dt>
                <dd>{questions.length}</dd>
              </div>
              <div>
                <dt>Answered</dt>
                <dd>{answeredCount}</dd>
              </div>
              <div>
                <dt>Unanswered</dt>
                <dd className={unansweredCount > 0 ? 'text-warning' : ''}>{unansweredCount}</dd>
              </div>
            </dl>

            {unansweredCount > 0 && (
              <div className="alert alert-warning">
                You have {unansweredCount} unanswered question{unansweredCount === 1 ? '' : 's'}.
                Unanswered questions receive 0 marks.
              </div>
            )}

            {(hasSavingInProgress || hasFailedSaves) && (
              <div className="alert alert-warning">
                {hasSavingInProgress
                  ? 'An answer is still saving. Wait a moment or proceed to submit.'
                  : 'Some answers failed to save. Clicking Confirm will retry saving before submitting.'}
              </div>
            )}

            {submitError && <div className="alert alert-danger">{submitError}</div>}

            <div className="modal-actions">
              <button
                type="button"
                className="btn btn-secondary"
                onClick={() => setShowConfirmModal(false)}
                disabled={submitting}
              >
                Continue Exam
              </button>
              <button
                type="button"
                className="btn btn-primary"
                onClick={handleConfirmSubmit}
                disabled={submitting}
              >
                {submitting ? 'Submitting...' : 'Confirm & Submit'}
              </button>
            </div>
          </div>
        </div>
      )}
    </section>
  );
}
