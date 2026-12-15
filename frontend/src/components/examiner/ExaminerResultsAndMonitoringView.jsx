import { useCallback, useEffect, useState } from 'react';
import { api } from '../../api/client';
import { formatDateTime } from '../../utils/examUtils';

export default function ExaminerResultsAndMonitoringView({
  mode, // 'results' | 'monitoring'
  examinations,
  initialExamId = '',
}) {
  const [selectedExamId, setSelectedExamId] = useState(
    () => initialExamId || examinations[0]?.id || ''
  );
  const [results, setResults] = useState([]);
  const [activitySummary, setActivitySummary] = useState(null);
  const [activityLogs, setActivityLogs] = useState([]);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState('');

  const effectiveExamId = selectedExamId || examinations[0]?.id || '';

  const loadData = useCallback(async () => {
    if (!effectiveExamId) return;
    setLoading(true);
    setError('');
    try {
      if (mode === 'results') {
        const data = await api.getExamResults(effectiveExamId);
        setResults(data);
      } else {
        const [summary, logs] = await Promise.all([
          api.getExamActivitySummary(effectiveExamId),
          api.getExamActivityLogs(effectiveExamId),
        ]);
        setActivitySummary(summary);
        setActivityLogs(logs);
      }
    } catch (err) {
      setError(err.message || 'Failed to load examination data.');
    } finally {
      setLoading(false);
    }
  }, [effectiveExamId, mode]);

  useEffect(() => {
    loadData();
  }, [loadData]);

  return (
    <div className="examiner-stack">
      <div className="section-header">
        <div>
          <h1 className="page-title">
            {mode === 'results' ? 'Examination Results' : 'Activity Monitoring'}
          </h1>
          <p className="page-subtitle">
            {mode === 'results'
              ? 'Review finalized student scores and pass/fail outcomes for your examinations.'
              : 'Review browser activity events logged during active student attempts.'}
          </p>
        </div>
        <div className="table-actions">
          <select
            aria-label="Select examination"
            className="filter-select"
            value={effectiveExamId}
            onChange={(e) => setSelectedExamId(e.target.value)}
            disabled={examinations.length === 0}
          >
            {examinations.length === 0 ? (
              <option value="">No examinations available</option>
            ) : (
              examinations.map((ex) => (
                <option key={ex.id} value={ex.id}>
                  {ex.title} ({ex.subjectName})
                </option>
              ))
            )}
          </select>
          <button
            type="button"
            className="btn btn-secondary"
            onClick={loadData}
            disabled={loading || !effectiveExamId}
          >
            {loading ? 'Refreshing...' : 'Refresh'}
          </button>
        </div>
      </div>

      {error && (
        <div className="alert alert-danger" role="alert">
          {error}
        </div>
      )}

      {!effectiveExamId ? (
        <div className="card empty-state">
          <p>Create an examination first to view {mode === 'results' ? 'results' : 'activity logs'}.</p>
        </div>
      ) : mode === 'results' ? (
        <div className="card">
          {loading ? (
            <p className="page-subtitle">Loading results...</p>
          ) : results.length === 0 ? (
            <p className="page-subtitle">No finalized student attempts for this examination yet.</p>
          ) : (
            <div className="table-wrap">
              <table className="data-table">
                <thead>
                  <tr>
                    <th>Student</th>
                    <th>Status</th>
                    <th>Score</th>
                    <th>Result</th>
                    <th>Started</th>
                    <th>Submitted</th>
                  </tr>
                </thead>
                <tbody>
                  {results.map((r) => (
                    <tr key={r.attemptId}>
                      <td>
                        {r.studentName} ({r.studentEmail})
                      </td>
                      <td>{r.status}</td>
                      <td>
                        {r.obtainedMarks} / {r.totalMarks} ({r.percentage}%)
                      </td>
                      <td>
                        <span
                          className={`status-pill ${r.isPassed ? 'status-success' : 'status-warning'}`}
                        >
                          {r.isPassed ? 'Passed' : 'Not Passed'}
                        </span>
                      </td>
                      <td>{formatDateTime(r.startedAtUtc)}</td>
                      <td>{formatDateTime(r.submittedAtUtc)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </div>
      ) : (
        <>
          <div className="card">
            <h2 className="panel-heading">
              Summary (Total Events: {activitySummary?.totalEvents ?? 0})
            </h2>
            {loading ? (
              <p className="page-subtitle">Loading activity summary...</p>
            ) : !activitySummary || activitySummary.students.length === 0 ? (
              <p className="page-subtitle">No browser activity events logged for this examination.</p>
            ) : (
              <div className="table-wrap">
                <table className="data-table">
                  <thead>
                    <tr>
                      <th>Student</th>
                      <th>Total Events</th>
                      <th>Breakdown</th>
                      <th>Last Event</th>
                    </tr>
                  </thead>
                  <tbody>
                    {activitySummary.students.map((st) => (
                      <tr key={st.examAttemptId}>
                        <td>
                          {st.studentName} ({st.studentEmail})
                        </td>
                        <td>
                          <strong>{st.totalEvents}</strong>
                        </td>
                        <td>
                          {Object.entries(st.eventCounts || {})
                            .map(([k, v]) => `${k}: ${v}`)
                            .join(' · ')}
                        </td>
                        <td>{formatDateTime(st.lastEventAtUtc)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>

          <div className="card">
            <h2 className="panel-heading">Chronological Event Log ({activityLogs.length})</h2>
            {loading ? (
              <p className="page-subtitle">Loading event log...</p>
            ) : activityLogs.length === 0 ? (
              <p className="page-subtitle">No events recorded yet.</p>
            ) : (
              <div className="table-wrap">
                <table className="data-table">
                  <thead>
                    <tr>
                      <th>Time</th>
                      <th>Student</th>
                      <th>Event</th>
                      <th>Details</th>
                    </tr>
                  </thead>
                  <tbody>
                    {activityLogs.map((log) => (
                      <tr key={log.id}>
                        <td>{formatDateTime(log.occurredAtUtc)}</td>
                        <td>{log.studentName}</td>
                        <td>
                          <span className="status-pill status-warning">{log.eventType}</span>
                        </td>
                        <td>{log.details || '—'}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>
        </>
      )}
    </div>
  );
}
