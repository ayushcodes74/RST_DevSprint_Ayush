import { useCallback, useEffect, useState } from 'react';
import { api } from '../api/client';
import { formatDateTime } from '../utils/examUtils';

export default function ExaminerDashboardView() {
  const [examinations, setExaminations] = useState([]);
  const [subjects, setSubjects] = useState([]);
  const [questions, setQuestions] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  const [selectedExamId, setSelectedExamId] = useState(null);
  const [results, setResults] = useState([]);
  const [activitySummary, setActivitySummary] = useState(null);
  const [detailLoading, setDetailLoading] = useState(false);

  const loadExaminerData = useCallback(async () => {
    setLoading(true);
    setError('');
    try {
      const [examList, subjectList, questionList] = await Promise.all([
        api.getExaminations(),
        api.getSubjects(),
        api.getQuestions(),
      ]);
      setExaminations(examList);
      setSubjects(subjectList);
      setQuestions(questionList);
    } catch (err) {
      setError(err.message || 'Failed to load examiner dashboard data.');
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    loadExaminerData();
  }, [loadExaminerData]);

  async function handleInspectExam(examId) {
    setSelectedExamId(examId);
    setDetailLoading(true);
    try {
      const [examResults, summary] = await Promise.all([
        api.getExamResults(examId),
        api.getExamActivitySummary(examId),
      ]);
      setResults(examResults);
      setActivitySummary(summary);
    } catch (err) {
      setError(err.message || 'Failed to load examination results and activity.');
    } finally {
      setDetailLoading(false);
    }
  }

  return (
    <section className="page-container" aria-labelledby="examiner-heading">
      <div className="section-header">
        <div>
          <h1 id="examiner-heading" className="page-title">
            Examiner Dashboard
          </h1>
          <p className="page-subtitle">
            Overview of your subjects, MCQ bank, examinations, student results, and activity logs.
          </p>
        </div>
        <button type="button" className="btn btn-secondary" onClick={loadExaminerData} disabled={loading}>
          {loading ? 'Refreshing...' : 'Refresh'}
        </button>
      </div>

      {error && (
        <div className="alert alert-danger" role="alert">
          {error}
        </div>
      )}

      <div className="stats-grid">
        <div className="card stat-card">
          <span className="stat-label">Subjects</span>
          <strong className="stat-value">{loading ? '—' : subjects.length}</strong>
        </div>
        <div className="card stat-card">
          <span className="stat-label">My MCQ Questions</span>
          <strong className="stat-value">{loading ? '—' : questions.length}</strong>
        </div>
        <div className="card stat-card">
          <span className="stat-label">My Examinations</span>
          <strong className="stat-value">{loading ? '—' : examinations.length}</strong>
        </div>
      </div>

      <div className="card" style={{ marginTop: '1.25rem' }}>
        <h2 className="panel-heading">My Examinations</h2>
        {loading ? (
          <p className="page-subtitle">Loading examinations...</p>
        ) : examinations.length === 0 ? (
          <p className="page-subtitle">No examinations created yet.</p>
        ) : (
          <div className="table-wrap">
            <table className="data-table">
              <thead>
                <tr>
                  <th>Title</th>
                  <th>Subject</th>
                  <th>Questions</th>
                  <th>Marks (Pass/Total)</th>
                  <th>Status</th>
                  <th>Schedule</th>
                  <th>Actions</th>
                </tr>
              </thead>
              <tbody>
                {examinations.map((exam) => (
                  <tr key={exam.id}>
                    <td>{exam.title}</td>
                    <td>{exam.subjectName}</td>
                    <td>{exam.questionCount}</td>
                    <td>
                      {exam.passingMarks} / {exam.totalMarks}
                    </td>
                    <td>
                      <span className={`status-pill ${exam.isPublished ? 'status-success' : 'status-neutral'}`}>
                        {exam.isPublished ? 'Published' : 'Draft'}
                      </span>
                    </td>
                    <td>{exam.startsAtUtc ? formatDateTime(exam.startsAtUtc) : 'Immediate'}</td>
                    <td>
                      <button
                        type="button"
                        className="btn btn-small btn-secondary"
                        onClick={() => handleInspectExam(exam.id)}
                      >
                        Results &amp; Activity
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>

      {selectedExamId && (
        <div className="card" style={{ marginTop: '1.25rem' }}>
          <h2 className="panel-heading">Examination Results &amp; Activity Summary</h2>
          {detailLoading ? (
            <p className="page-subtitle">Loading details...</p>
          ) : (
            <>
              <p className="page-subtitle" style={{ marginBottom: '0.75rem' }}>
                Total Monitoring Events Logged: <strong>{activitySummary?.totalEvents ?? 0}</strong>
              </p>
              {results.length === 0 ? (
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
                            <span className={`status-pill ${r.isPassed ? 'status-success' : 'status-warning'}`}>
                              {r.isPassed ? 'Passed' : 'Not Passed'}
                            </span>
                          </td>
                          <td>{formatDateTime(r.submittedAtUtc)}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
            </>
          )}
        </div>
      )}
    </section>
  );
}
