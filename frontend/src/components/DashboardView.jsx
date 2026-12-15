import { formatDateTime, getExamStatus } from '../utils/examUtils';

export default function DashboardView({
  exams,
  results,
  activeAttempts,
  serverOffsetMs,
  loading,
  error,
  onRefresh,
  onOpenInstructions,
  onResumeExam,
  onViewResult,
}) {
  const resultByExamId = new Map(results.map((r) => [r.examinationId, r]));
  const attemptByExamId = new Map(activeAttempts.map((a) => [a.examinationId, a]));
  const serverNowMs = Date.now() + serverOffsetMs;

  return (
    <section className="page-container" aria-labelledby="dashboard-heading">
      <div className="section-header">
        <div>
          <h1 id="dashboard-heading" className="page-title">
            Assigned Examinations
          </h1>
          <p className="page-subtitle">
            All scheduled times and eligibility checks are enforced by the server in real time.
          </p>
        </div>
        <button
          type="button"
          className="btn btn-secondary"
          onClick={onRefresh}
          disabled={loading}
        >
          {loading ? 'Refreshing...' : 'Refresh'}
        </button>
      </div>

      {error && (
        <div className="alert alert-danger" role="alert">
          <span>{error}</span>
          <button type="button" className="btn btn-small btn-secondary" onClick={onRefresh}>
            Retry
          </button>
        </div>
      )}

      {loading ? (
        <div className="exam-grid" aria-label="Loading examinations">
          {[1, 2, 3].map((n) => (
            <div key={n} className="card skeleton-card">
              <div className="skeleton skeleton-title" />
              <div className="skeleton skeleton-line" />
              <div className="skeleton skeleton-line short" />
            </div>
          ))}
        </div>
      ) : exams.length === 0 ? (
        <div className="card empty-state">
          <h2>No Assigned Examinations</h2>
          <p>
            You do not have any published examinations assigned right now. Check back later or
            contact your examiner.
          </p>
        </div>
      ) : (
        <div className="exam-grid">
          {exams.map((exam) => {
            const status = getExamStatus(exam, resultByExamId, attemptByExamId, serverNowMs);
            const result = resultByExamId.get(exam.id);
            const activeAttempt = attemptByExamId.get(exam.id);

            return (
              <article key={exam.id} className="card exam-card">
                <div className="exam-card-top">
                  <span className="subject-pill">{exam.subjectName}</span>
                  <span className={`status-pill status-${status.tone}`}>{status.label}</span>
                </div>

                <h2 className="exam-title">{exam.title}</h2>

                <dl className="exam-meta">
                  <div>
                    <dt>Questions</dt>
                    <dd>{exam.questionCount}</dd>
                  </div>
                  <div>
                    <dt>Duration</dt>
                    <dd>{exam.durationMinutes ? `${exam.durationMinutes} min` : 'Untimed'}</dd>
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
                    <span className="meta-label">Starts:</span>{' '}
                    <span>{exam.startsAtUtc ? formatDateTime(exam.startsAtUtc) : 'Immediate'}</span>
                  </div>
                  <div>
                    <span className="meta-label">Ends:</span>{' '}
                    <span>{exam.endsAtUtc ? formatDateTime(exam.endsAtUtc) : 'No fixed end'}</span>
                  </div>
                </div>

                <div className="exam-card-actions">
                  {status.key === 'completed' && result ? (
                    <button
                      type="button"
                      className="btn btn-primary btn-full"
                      onClick={() => onViewResult(result)}
                    >
                      View Result ({result.obtainedMarks}/{result.totalMarks})
                    </button>
                  ) : status.key === 'in-progress' && activeAttempt ? (
                    <button
                      type="button"
                      className="btn btn-primary btn-full"
                      onClick={() => onResumeExam(exam, activeAttempt)}
                    >
                      Resume Examination
                    </button>
                  ) : status.key === 'available' ? (
                    <button
                      type="button"
                      className="btn btn-primary btn-full"
                      onClick={() => onOpenInstructions(exam)}
                    >
                      View Instructions
                    </button>
                  ) : (
                    <button
                      type="button"
                      className="btn btn-secondary btn-full"
                      onClick={() => onOpenInstructions(exam)}
                    >
                      {status.key === 'upcoming' ? 'Not Started Yet · View Details' : 'Window Closed · View Details'}
                    </button>
                  )}
                </div>
              </article>
            );
          })}
        </div>
      )}
    </section>
  );
}
