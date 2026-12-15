import { useCallback, useEffect, useState } from 'react';
import { api } from '../api/client';
import { formatDateTime } from '../utils/examUtils';
import ExaminerCreateExamView from './examiner/ExaminerCreateExamView';
import ExaminerExamsView from './examiner/ExaminerExamsView';
import ExaminerQuestionBankView from './examiner/ExaminerQuestionBankView';
import ExaminerResultsAndMonitoringView from './examiner/ExaminerResultsAndMonitoringView';

const NAV_ITEMS = [
  { id: 'overview', label: 'Dashboard' },
  { id: 'exams', label: 'My Examinations' },
  { id: 'create', label: 'Create Examination' },
  { id: 'questions', label: 'Question Bank' },
  { id: 'results', label: 'Results' },
  { id: 'monitoring', label: 'Activity Monitoring' },
];

export default function ExaminerDashboardView() {
  const [activeTab, setActiveTab] = useState('overview');
  const [examinations, setExaminations] = useState([]);
  const [subjects, setSubjects] = useState([]);
  const [questions, setQuestions] = useState([]);
  const [students, setStudents] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  const [selectedExamDetail, setSelectedExamDetail] = useState(null);
  const [editingExam, setEditingExam] = useState(null);
  const [focusedResultsExamId, setFocusedResultsExamId] = useState('');

  const loadExaminerData = useCallback(async () => {
    setLoading(true);
    setError('');
    try {
      const [examList, subjectList, questionList, studentList] = await Promise.all([
        api.getExaminations(),
        api.getSubjects(),
        api.getQuestions(),
        api.getActiveStudents(),
      ]);
      setExaminations(examList);
      setSubjects(subjectList);
      setQuestions(questionList);
      setStudents(studentList);
    } catch (err) {
      setError(err.message || 'Failed to load examiner dashboard data.');
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    loadExaminerData();
  }, [loadExaminerData]);

  async function handleExamSaved(savedDetail) {
    setEditingExam(null);
    setSelectedExamDetail(savedDetail);
    await loadExaminerData();
    setActiveTab('exams');
  }

  function handleStartCreate() {
    setEditingExam(null);
    setActiveTab('create');
  }

  function handleStartEdit(detail) {
    setEditingExam(detail);
    setActiveTab('create');
  }

  function handleInspectResults(examId) {
    setFocusedResultsExamId(examId);
    setActiveTab('results');
  }

  return (
    <div className="page-container examiner-shell">
      <aside className="card examiner-sidebar" aria-label="Examiner Navigation">
        <div className="sidebar-title">Examiner Menu</div>
        <nav className="sidebar-nav">
          {NAV_ITEMS.map((item) => (
            <button
              key={item.id}
              type="button"
              className={`sidebar-link ${activeTab === item.id ? 'sidebar-link-active' : ''}`}
              onClick={() => {
                if (item.id === 'create') {
                  setEditingExam(null);
                }
                setActiveTab(item.id);
              }}
            >
              {item.label}
            </button>
          ))}
        </nav>
      </aside>

      <div className="examiner-main">
        {error && (
          <div className="alert alert-danger" role="alert">
            <span>{error}</span>
            <button type="button" className="btn btn-small btn-secondary" onClick={loadExaminerData}>
              Retry
            </button>
          </div>
        )}

        {activeTab === 'overview' && (
          <div className="examiner-stack">
            <div className="section-header">
              <div>
                <h1 className="page-title">Examiner Dashboard</h1>
                <p className="page-subtitle">
                  Create examinations, manage your MCQ bank, and review student results and activity.
                </p>
              </div>
              <div className="table-actions">
                <button type="button" className="btn btn-secondary" onClick={loadExaminerData} disabled={loading}>
                  {loading ? 'Refreshing...' : 'Refresh'}
                </button>
                <button type="button" className="btn btn-primary" onClick={handleStartCreate}>
                  + Create Examination
                </button>
              </div>
            </div>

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
              <div className="card stat-card">
                <span className="stat-label">Active Students</span>
                <strong className="stat-value">{loading ? '—' : students.length}</strong>
              </div>
            </div>

            <div className="card">
              <div className="section-header" style={{ marginBottom: '0.85rem' }}>
                <h2 className="panel-heading" style={{ margin: 0 }}>
                  Recent Examinations
                </h2>
                <button
                  type="button"
                  className="btn btn-small btn-secondary"
                  onClick={() => setActiveTab('exams')}
                >
                  View All
                </button>
              </div>

              {loading ? (
                <p className="page-subtitle">Loading examinations...</p>
              ) : examinations.length === 0 ? (
                <div className="empty-state">
                  <p>No examinations created yet.</p>
                  <button type="button" className="btn btn-primary" onClick={handleStartCreate}>
                    + Create Your First Examination
                  </button>
                </div>
              ) : (
                <div className="table-wrap">
                  <table className="data-table">
                    <thead>
                      <tr>
                        <th>Title</th>
                        <th>Subject</th>
                        <th>Questions</th>
                        <th>Status</th>
                        <th>Schedule</th>
                      </tr>
                    </thead>
                    <tbody>
                      {examinations.slice(0, 5).map((exam) => (
                        <tr key={exam.id}>
                          <td>{exam.title}</td>
                          <td>{exam.subjectName}</td>
                          <td>{exam.questionCount}</td>
                          <td>
                            <span
                              className={`status-pill ${exam.isPublished ? 'status-success' : 'status-neutral'}`}
                            >
                              {exam.isPublished ? 'Published' : 'Draft'}
                            </span>
                          </td>
                          <td>{exam.startsAtUtc ? formatDateTime(exam.startsAtUtc) : 'Immediate'}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
            </div>
          </div>
        )}

        {activeTab === 'exams' && (
          <ExaminerExamsView
            examinations={examinations}
            selectedExamDetail={selectedExamDetail}
            onSelectExamDetail={setSelectedExamDetail}
            onEditExam={handleStartEdit}
            onCreateNew={handleStartCreate}
            onDataChanged={loadExaminerData}
            onInspectResults={handleInspectResults}
          />
        )}

        {activeTab === 'create' && (
          <ExaminerCreateExamView
            subjects={subjects}
            questions={questions}
            students={students}
            editingExam={editingExam}
            onSaved={handleExamSaved}
            onCancel={() => {
              setEditingExam(null);
              setActiveTab('exams');
            }}
          />
        )}

        {activeTab === 'questions' && (
          <ExaminerQuestionBankView
            subjects={subjects}
            questions={questions}
            onDataChanged={loadExaminerData}
          />
        )}

        {activeTab === 'results' && (
          <ExaminerResultsAndMonitoringView
            key="results"
            mode="results"
            examinations={examinations}
            initialExamId={focusedResultsExamId}
          />
        )}

        {activeTab === 'monitoring' && (
          <ExaminerResultsAndMonitoringView
            key="monitoring"
            mode="monitoring"
            examinations={examinations}
            initialExamId={focusedResultsExamId}
          />
        )}
      </div>
    </div>
  );
}
