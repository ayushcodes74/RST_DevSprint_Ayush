import { useCallback, useEffect, useState } from 'react';
import { api } from '../../api/client';
import { formatDateTime } from '../../utils/examUtils';

const EVENT_TYPE_OPTIONS = [
  'TabHidden',
  'WindowBlur',
  'WindowFocus',
  'FullscreenExit',
  'CopyAttempt',
  'PasteAttempt',
  'ContextMenu',
  'CameraPermissionDenied',
  'CameraUnavailable',
  'FaceAbsent',
  'MultipleFaces',
];

const REVIEW_STATUS_OPTIONS = ['Unreviewed', 'Reviewed', 'Dismissed', 'RequiresFollowUp'];

function getPriorityPillClass(label) {
  if (label === 'High review priority') return 'status-danger';
  if (label === 'Needs review') return 'status-warning';
  return 'status-success';
}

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
  const [pagedLogs, setPagedLogs] = useState({ items: [], totalCount: 0, page: 1, pageSize: 25 });

  // Filters & pagination for monitoring mode
  const [studentFilter, setStudentFilter] = useState('');
  const [eventTypeFilter, setEventTypeFilter] = useState('');
  const [reviewStatusFilter, setReviewStatusFilter] = useState('');
  const [fromLocal, setFromLocal] = useState('');
  const [toLocal, setToLocal] = useState('');
  const [page, setPage] = useState(1);

  // Inline review editing state
  const [reviewingLogId, setReviewingLogId] = useState(null);
  const [reviewStatusInput, setReviewStatusInput] = useState('Reviewed');
  const [reviewNotesInput, setReviewNotesInput] = useState('');
  const [reviewSaving, setReviewSaving] = useState(false);
  const [exporting, setExporting] = useState(false);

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
        const filters = {
          studentId: studentFilter || undefined,
          eventType: eventTypeFilter || undefined,
          reviewStatus: reviewStatusFilter || undefined,
          fromUtc: fromLocal ? new Date(fromLocal).toISOString() : undefined,
          toUtc: toLocal ? new Date(toLocal).toISOString() : undefined,
          page,
          pageSize: 25,
        };
        const [summary, logsPage] = await Promise.all([
          api.getExamActivitySummary(effectiveExamId),
          api.getExamActivityLogs(effectiveExamId, filters),
        ]);
        setActivitySummary(summary);
        setPagedLogs(logsPage);
      }
    } catch (err) {
      setError(err.message || 'Failed to load examination data.');
    } finally {
      setLoading(false);
    }
  }, [
    effectiveExamId,
    mode,
    studentFilter,
    eventTypeFilter,
    reviewStatusFilter,
    fromLocal,
    toLocal,
    page,
  ]);

  useEffect(() => {
    loadData();
  }, [loadData]);

  async function handleExportCsv() {
    if (!effectiveExamId || exporting) return;
    setExporting(true);
    setError('');
    try {
      await api.downloadExamActivityCsv(effectiveExamId);
    } catch (err) {
      setError(err.message || 'Failed to export CSV report.');
    } finally {
      setExporting(false);
    }
  }

  function openReviewEditor(log) {
    setReviewingLogId(log.id);
    setReviewStatusInput(log.reviewStatus === 'Unreviewed' ? 'Reviewed' : log.reviewStatus);
    setReviewNotesInput(log.reviewerNotes || '');
  }

  async function handleSubmitReview(logId) {
    if (!effectiveExamId || reviewSaving) return;
    setReviewSaving(true);
    setError('');
    try {
      await api.reviewActivityLog(
        effectiveExamId,
        logId,
        reviewStatusInput,
        reviewNotesInput.trim() || null
      );
      setReviewingLogId(null);
      await loadData();
    } catch (err) {
      setError(err.message || 'Failed to save review decision.');
    } finally {
      setReviewSaving(false);
    }
  }

  const totalPages = Math.max(1, Math.ceil((pagedLogs.totalCount || 0) / (pagedLogs.pageSize || 25)));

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
              : 'Review browser and camera signals, priority explanations, and audit decisions. Signals are for human review, not automatic verdicts.'}
          </p>
        </div>
        <div className="table-actions">
          <select
            aria-label="Select examination"
            className="filter-select"
            value={effectiveExamId}
            onChange={(e) => {
              setSelectedExamId(e.target.value);
              setPage(1);
            }}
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
          {mode === 'monitoring' && effectiveExamId && (
            <button
              type="button"
              className="btn btn-secondary"
              onClick={handleExportCsv}
              disabled={exporting}
            >
              {exporting ? 'Exporting...' : 'Export CSV'}
            </button>
          )}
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
          <span>{error}</span>
          <button type="button" className="btn btn-small btn-secondary" onClick={loadData}>
            Retry
          </button>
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
              Review Priority Summary (Total Events: {activitySummary?.totalEvents ?? 0})
            </h2>
            {loading ? (
              <p className="page-subtitle">Loading activity summary...</p>
            ) : !activitySummary || activitySummary.students.length === 0 ? (
              <p className="page-subtitle">No monitoring signals logged for this examination.</p>
            ) : (
              <div className="table-wrap">
                <table className="data-table">
                  <thead>
                    <tr>
                      <th>Student &amp; Attempt</th>
                      <th>Priority</th>
                      <th>Total</th>
                      <th>Signal Counts</th>
                      <th>Priority Explanation</th>
                    </tr>
                  </thead>
                  <tbody>
                    {activitySummary.students.map((st) => {
                      const c = st.eventCounts || {};
                      const camErrors = (c.CameraPermissionDenied || 0) + (c.CameraUnavailable || 0);
                      return (
                        <tr key={st.examAttemptId}>
                          <td>
                            <div>
                              <strong>{st.studentName}</strong>
                            </div>
                            <div className="user-role">
                              {st.studentEmail} · {st.attemptStatus}
                            </div>
                          </td>
                          <td>
                            <span className={`status-pill ${getPriorityPillClass(st.reviewPriorityLabel)}`}>
                              {st.reviewPriorityLabel} ({st.reviewPriorityScore})
                            </span>
                          </td>
                          <td>
                            <strong>{st.TotalEvents ?? st.totalEvents}</strong>
                          </td>
                          <td>
                            <div className="user-role">
                              Tab: {c.TabHidden || 0} · Blur: {c.WindowBlur || 0} · Fullscreen:{' '}
                              {c.FullscreenExit || 0}
                            </div>
                            <div className="user-role">
                              Face Absent: {c.FaceAbsent || 0} · Multi-Face: {c.MultipleFaces || 0} ·
                              Cam Err: {camErrors}
                            </div>
                          </td>
                          <td>
                            <div className="user-role">
                              {(st.reviewPriorityReasons || []).join(' · ')}
                            </div>
                          </td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
              </div>
            )}
          </div>

          <div className="card">
            <div className="section-header" style={{ marginBottom: '1rem' }}>
              <h2 className="panel-heading" style={{ margin: 0 }}>
                Event Timeline ({pagedLogs.totalCount})
              </h2>
            </div>

            <div className="form-grid" style={{ marginBottom: '1rem' }}>
              <div className="field">
                <label htmlFor="mon-student">Student</label>
                <select
                  id="mon-student"
                  value={studentFilter}
                  onChange={(e) => {
                    setStudentFilter(e.target.value);
                    setPage(1);
                  }}
                >
                  <option value="">All Students</option>
                  {(activitySummary?.students || []).map((st) => (
                    <option key={st.studentId} value={st.studentId}>
                      {st.studentName}
                    </option>
                  ))}
                </select>
              </div>

              <div className="field">
                <label htmlFor="mon-event">Event Type</label>
                <select
                  id="mon-event"
                  value={eventTypeFilter}
                  onChange={(e) => {
                    setEventTypeFilter(e.target.value);
                    setPage(1);
                  }}
                >
                  <option value="">All Events</option>
                  {EVENT_TYPE_OPTIONS.map((ev) => (
                    <option key={ev} value={ev}>
                      {ev}
                    </option>
                  ))}
                </select>
              </div>

              <div className="field">
                <label htmlFor="mon-review">Review Status</label>
                <select
                  id="mon-review"
                  value={reviewStatusFilter}
                  onChange={(e) => {
                    setReviewStatusFilter(e.target.value);
                    setPage(1);
                  }}
                >
                  <option value="">All Statuses</option>
                  {REVIEW_STATUS_OPTIONS.map((rs) => (
                    <option key={rs} value={rs}>
                      {rs}
                    </option>
                  ))}
                </select>
              </div>

              <div className="field">
                <label htmlFor="mon-from">From (Local Time)</label>
                <input
                  id="mon-from"
                  type="datetime-local"
                  value={fromLocal}
                  onChange={(e) => {
                    setFromLocal(e.target.value);
                    setPage(1);
                  }}
                />
              </div>

              <div className="field">
                <label htmlFor="mon-to">To (Local Time)</label>
                <input
                  id="mon-to"
                  type="datetime-local"
                  value={toLocal}
                  onChange={(e) => {
                    setToLocal(e.target.value);
                    setPage(1);
                  }}
                />
              </div>
            </div>

            {loading ? (
              <p className="page-subtitle">Loading event log...</p>
            ) : pagedLogs.items.length === 0 ? (
              <p className="page-subtitle">No events match the current filters.</p>
            ) : (
              <>
                <div className="table-wrap">
                  <table className="data-table">
                    <thead>
                      <tr>
                        <th>Time</th>
                        <th>Student</th>
                        <th>Event</th>
                        <th>Details</th>
                        <th>Review Status</th>
                        <th>Actions</th>
                      </tr>
                    </thead>
                    <tbody>
                      {pagedLogs.items.map((log) => (
                        <tr key={log.id}>
                          <td>{formatDateTime(log.occurredAtUtc)}</td>
                          <td>
                            <div>{log.studentName}</div>
                            <div className="user-role">{log.attemptStatus}</div>
                          </td>
                          <td>
                            <span className="status-pill status-warning">{log.eventType}</span>
                            {log.durationSeconds != null && (
                              <div className="user-role">{log.durationSeconds}s</div>
                            )}
                          </td>
                          <td>{log.details || '—'}</td>
                          <td>
                            <span
                              className={`status-pill ${
                                log.reviewStatus === 'Dismissed'
                                  ? 'status-neutral'
                                  : log.reviewStatus === 'RequiresFollowUp'
                                    ? 'status-danger'
                                    : log.reviewStatus === 'Reviewed'
                                      ? 'status-success'
                                      : 'status-info'
                              }`}
                            >
                              {log.reviewStatus}
                            </span>
                            {log.reviewerNotes && (
                              <div className="user-role">{log.reviewerNotes}</div>
                            )}
                            {log.reviewAudits && log.reviewAudits.length > 0 && (
                              <div className="user-role">
                                Audit: {log.reviewAudits[0].reviewerName} (
                                {log.reviewAudits[0].previousStatus} →{' '}
                                {log.reviewAudits[0].newStatus})
                              </div>
                            )}
                          </td>
                          <td>
                            {reviewingLogId === log.id ? (
                              <div className="review-inline-box">
                                <select
                                  aria-label="Review decision"
                                  value={reviewStatusInput}
                                  onChange={(e) => setReviewStatusInput(e.target.value)}
                                  disabled={reviewSaving}
                                >
                                  {REVIEW_STATUS_OPTIONS.map((rs) => (
                                    <option key={rs} value={rs}>
                                      {rs}
                                    </option>
                                  ))}
                                </select>
                                <input
                                  aria-label="Reviewer notes"
                                  placeholder="Optional notes"
                                  value={reviewNotesInput}
                                  onChange={(e) => setReviewNotesInput(e.target.value)}
                                  disabled={reviewSaving}
                                />
                                <div className="table-actions">
                                  <button
                                    type="button"
                                    className="btn btn-small btn-primary"
                                    onClick={() => handleSubmitReview(log.id)}
                                    disabled={reviewSaving}
                                  >
                                    Save
                                  </button>
                                  <button
                                    type="button"
                                    className="btn btn-small btn-secondary"
                                    onClick={() => setReviewingLogId(null)}
                                    disabled={reviewSaving}
                                  >
                                    Cancel
                                  </button>
                                </div>
                              </div>
                            ) : (
                              <button
                                type="button"
                                className="btn btn-small btn-secondary"
                                onClick={() => openReviewEditor(log)}
                              >
                                Review
                              </button>
                            )}
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>

                <div className="question-nav" style={{ marginTop: '1rem' }}>
                  <button
                    type="button"
                    className="btn btn-small btn-secondary"
                    onClick={() => setPage((p) => Math.max(1, p - 1))}
                    disabled={page <= 1}
                  >
                    ← Previous
                  </button>
                  <span className="user-role">
                    Page {page} of {totalPages} ({pagedLogs.totalCount} total)
                  </span>
                  <button
                    type="button"
                    className="btn btn-small btn-secondary"
                    onClick={() => setPage((p) => Math.min(totalPages, p + 1))}
                    disabled={page >= totalPages}
                  >
                    Next →
                  </button>
                </div>
              </>
            )}
          </div>
        </>
      )}
    </div>
  );
}
