import { useState } from 'react';
import { api } from '../api/client';
import { formatDateTime } from '../utils/examUtils';

export default function InstructionsView({
  exam,
  existingAttempt,
  onBack,
  onAttemptReady,
  onResultReady,
}) {
  const [starting, setStarting] = useState(false);
  const [error, setError] = useState('');

  async function handleStartOrResume() {
    setError('');
    setStarting(true);

    try {
      if (existingAttempt && existingAttempt.status === 'InProgress') {
        const freshAttempt = await api.getAttemptByExam(exam.id);
        if (freshAttempt.status !== 'InProgress') {
          const result = await api.getAttemptResult(freshAttempt.id);
          onResultReady(result);
          return;
        }
        onAttemptReady(freshAttempt);
        return;
      }

      const attempt = await api.startAttempt(exam.id);
      onAttemptReady(attempt);
    } catch (err) {
      // If an active attempt already exists or was auto-finalized, try fetching it cleanly
      if (err.status === 409) {
        try {
          const existing = await api.getAttemptByExam(exam.id);
          if (existing.status === 'InProgress') {
            onAttemptReady(existing);
            return;
          }
          const result = await api.getAttemptResult(existing.id);
          onResultReady(result);
          return;
        } catch {
          // Fall through to display the server error message
        }
      }
      setError(err.message || 'Unable to start the examination.');
    } finally {
      setStarting(false);
    }
  }

  return (
    <section className="page-container narrow" aria-labelledby="instructions-heading">
      <button type="button" className="btn btn-link" onClick={onBack} disabled={starting}>
        ← Back to Dashboard
      </button>

      <div className="card instructions-card">
        <div className="exam-card-top">
          <span className="subject-pill">{exam.subjectName}</span>
          <span className="status-pill status-info">Exam Instructions</span>
        </div>

        <h1 id="instructions-heading" className="instructions-title">
          {exam.title}
        </h1>

        <dl className="exam-meta instructions-meta">
          <div>
            <dt>Questions</dt>
            <dd>{exam.questionCount}</dd>
          </div>
          <div>
            <dt>Duration</dt>
            <dd>{exam.durationMinutes ? `${exam.durationMinutes} minutes` : 'Untimed'}</dd>
          </div>
          <div>
            <dt>Total Marks</dt>
            <dd>{exam.totalMarks}</dd>
          </div>
          <div>
            <dt>Passing Marks</dt>
            <dd>{exam.passingMarks}</dd>
          </div>
        </dl>

        <div className="exam-schedule">
          <div>
            <span className="meta-label">Scheduled Start:</span>{' '}
            <span>{exam.startsAtUtc ? formatDateTime(exam.startsAtUtc) : 'Available immediately'}</span>
          </div>
          <div>
            <span className="meta-label">Scheduled End:</span>{' '}
            <span>{exam.endsAtUtc ? formatDateTime(exam.endsAtUtc) : 'No fixed end time'}</span>
          </div>
        </div>

        <div className="rules-box">
          <h2>Important Rules</h2>
          <ul>
            <li>You are allowed a single attempt for this examination.</li>
            <li>
              Each question has four options (A, B, C, D). Unanswered questions receive zero marks.
            </li>
            <li>
              Your selected answers are autosaved to the server as you work.
            </li>
            <li>
              The countdown is governed by the server deadline (the earlier of your duration limit
              and the scheduled exam end time).
            </li>
            <li>
              If the deadline expires, your attempt is automatically submitted and evaluated.
            </li>
          </ul>
        </div>

        {error && (
          <div className="alert alert-danger" role="alert">
            {error}
          </div>
        )}

        <div className="instructions-actions">
          <button
            type="button"
            className="btn btn-secondary"
            onClick={onBack}
            disabled={starting}
          >
            Cancel
          </button>
          <button
            type="button"
            className="btn btn-primary"
            onClick={handleStartOrResume}
            disabled={starting}
          >
            {starting
              ? 'Loading Examination...'
              : existingAttempt?.status === 'InProgress'
                ? 'Resume Examination'
                : 'Start Examination'}
          </button>
        </div>
      </div>
    </section>
  );
}
