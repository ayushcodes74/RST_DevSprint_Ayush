import { computePercentage, formatDateTime } from '../utils/examUtils';

export default function ResultView({ result, onBackToDashboard }) {
  const percentage =
    typeof result.percentage === 'number'
      ? result.percentage
      : computePercentage(result.obtainedMarks, result.totalMarks);

  return (
    <section className="page-container narrow" aria-labelledby="result-heading">
      <button type="button" className="btn btn-link" onClick={onBackToDashboard}>
        ← Back to Dashboard
      </button>

      <div className="card result-card">
        <div className="exam-card-top">
          <span className="subject-pill">{result.subjectName}</span>
          <span className={`status-pill ${result.isPassed ? 'status-success' : 'status-warning'}`}>
            {result.isPassed ? 'Passed' : 'Not Passed'}
          </span>
        </div>

        <h1 id="result-heading" className="result-title">
          {result.examinationTitle}
        </h1>

        <div className="score-banner">
          <div className="score-primary">
            <span className="score-number">
              {result.obtainedMarks} / {result.totalMarks}
            </span>
            <span className="score-label">Obtained Marks</span>
          </div>
          <div className="score-secondary">
            <span className="score-number">{percentage}%</span>
            <span className="score-label">Percentage</span>
          </div>
        </div>

        <dl className="exam-meta result-meta">
          <div>
            <dt>Passing Marks</dt>
            <dd>{result.passingMarks}</dd>
          </div>
          <div>
            <dt>Submission Type</dt>
            <dd>{result.status === 'AutoSubmitted' ? 'Auto-Submitted (Deadline)' : 'Manual Submit'}</dd>
          </div>
          <div>
            <dt>Started At</dt>
            <dd>{formatDateTime(result.startedAtUtc)}</dd>
          </div>
          <div>
            <dt>Submitted At</dt>
            <dd>{formatDateTime(result.submittedAtUtc)}</dd>
          </div>
        </dl>

        <div className="instructions-actions">
          <button type="button" className="btn btn-primary" onClick={onBackToDashboard}>
            Return to Dashboard
          </button>
        </div>
      </div>
    </section>
  );
}
