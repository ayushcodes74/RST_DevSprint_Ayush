import { useState } from 'react';
import { api } from '../../api/client';
import { formatDateTime } from '../../utils/examUtils';

export default function ExaminerExamsView({
  examinations,
  selectedExamDetail,
  onSelectExamDetail,
  onEditExam,
  onCreateNew,
  onDataChanged,
  onInspectResults,
}) {
  const [busyId, setBusyId] = useState(null);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');

  async function handleViewDetails(examId) {
    setError('');
    setBusyId(examId);
    try {
      const detail = await api.getExaminationDetail(examId);
      onSelectExamDetail(detail);
    } catch (err) {
      setError(err.message || 'Failed to load examination details.');
    } finally {
      setBusyId(null);
    }
  }

  async function handleEditClick(examId) {
    setError('');
    setBusyId(examId);
    try {
      const detail = await api.getExaminationDetail(examId);
      onEditExam(detail);
    } catch (err) {
      setError(err.message || 'Failed to load examination for editing.');
    } finally {
      setBusyId(null);
    }
  }

  async function handleTogglePublish(exam) {
    setError('');
    setNotice('');
    setBusyId(exam.id);
    try {
      const updated = await api.setExaminationPublished(exam.id, !exam.isPublished);
      setNotice(
        updated.isPublished
          ? `"${updated.title}" is now Published.`
          : `"${updated.title}" was moved to Draft.`
      );
      if (selectedExamDetail?.id === exam.id) {
        onSelectExamDetail(updated);
      }
      await onDataChanged();
    } catch (err) {
      setError(err.message || 'Failed to update publish status.');
    } finally {
      setBusyId(null);
    }
  }

  async function handleDelete(exam) {
    if (!window.confirm(`Delete "${exam.title}"? This action cannot be undone.`)) {
      return;
    }
    setError('');
    setNotice('');
    setBusyId(exam.id);
    try {
      await api.deleteExamination(exam.id);
      if (selectedExamDetail?.id === exam.id) {
        onSelectExamDetail(null);
      }
      setNotice(`Examination "${exam.title}" deleted.`);
      await onDataChanged();
    } catch (err) {
      setError(err.message || 'Failed to delete examination.');
    } finally {
      setBusyId(null);
    }
  }

  return (
    <div className="examiner-stack">
      <div className="section-header">
        <div>
          <h1 className="page-title">My Examinations</h1>
          <p className="page-subtitle">
            View, edit, publish, or manage examinations you created.
          </p>
        </div>
        <button type="button" className="btn btn-primary" onClick={onCreateNew}>
          + Create Examination
        </button>
      </div>

      {error && (
        <div className="alert alert-danger" role="alert">
          {error}
        </div>
      )}

      {notice && (
        <div className="alert alert-warning" role="status">
          {notice}
        </div>
      )}

      <div className="card">
        {examinations.length === 0 ? (
          <div className="empty-state">
            <h2>No Examinations Yet</h2>
            <p>Create your first examination and select questions from your question bank.</p>
            <button type="button" className="btn btn-primary" onClick={onCreateNew}>
              Create Examination
            </button>
          </div>
        ) : (
          <div className="table-wrap">
            <table className="data-table">
              <thead>
                <tr>
                  <th>Title</th>
                  <th>Subject</th>
                  <th>Schedule</th>
                  <th>Duration</th>
                  <th>Questions</th>
                  <th>Assigned</th>
                  <th>Marks (Pass/Total)</th>
                  <th>Status</th>
                  <th>Actions</th>
                </tr>
              </thead>
              <tbody>
                {examinations.map((exam) => {
                  const isBusy = busyId === exam.id;
                  return (
                    <tr key={exam.id}>
                      <td>{exam.title}</td>
                      <td>{exam.subjectName}</td>
                      <td>
                        <div>{exam.startsAtUtc ? formatDateTime(exam.startsAtUtc) : 'Immediate'}</div>
                        <div className="user-role">
                          {exam.endsAtUtc ? `Ends: ${formatDateTime(exam.endsAtUtc)}` : 'No fixed end'}
                        </div>
                      </td>
                      <td>{exam.durationMinutes ? `${exam.durationMinutes} min` : 'Untimed'}</td>
                      <td>{exam.questionCount}</td>
                      <td>{exam.assignedStudentCount}</td>
                      <td>
                        {exam.passingMarks} / {exam.totalMarks}
                      </td>
                      <td>
                        <span
                          className={`status-pill ${exam.isPublished ? 'status-success' : 'status-neutral'}`}
                        >
                          {exam.isPublished ? 'Published' : 'Draft'}
                        </span>
                      </td>
                      <td>
                        <div className="table-actions">
                          <button
                            type="button"
                            className="btn btn-small btn-secondary"
                            onClick={() => handleViewDetails(exam.id)}
                            disabled={isBusy}
                          >
                            Details
                          </button>
                          <button
                            type="button"
                            className="btn btn-small btn-secondary"
                            onClick={() => handleEditClick(exam.id)}
                            disabled={isBusy}
                          >
                            Edit
                          </button>
                          <button
                            type="button"
                            className="btn btn-small btn-secondary"
                            onClick={() => handleTogglePublish(exam)}
                            disabled={isBusy}
                          >
                            {exam.isPublished ? 'Unpublish' : 'Publish'}
                          </button>
                          <button
                            type="button"
                            className="btn btn-small btn-secondary"
                            onClick={() => onInspectResults(exam.id)}
                            disabled={isBusy}
                          >
                            Results
                          </button>
                          <button
                            type="button"
                            className="btn btn-small btn-secondary"
                            onClick={() => handleDelete(exam)}
                            disabled={isBusy}
                          >
                            Delete
                          </button>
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

      {selectedExamDetail && (
        <div className="card form-section">
          <div className="section-header" style={{ marginBottom: '0.5rem' }}>
            <div>
              <h2 className="panel-heading" style={{ margin: 0 }}>
                {selectedExamDetail.title}
              </h2>
              <p className="page-subtitle">
                {selectedExamDetail.subjectName} · Total {selectedExamDetail.totalMarks} marks ·
                Passing {selectedExamDetail.passingMarks} marks
              </p>
            </div>
            <div className="table-actions">
              <button
                type="button"
                className="btn btn-small btn-primary"
                onClick={() => onEditExam(selectedExamDetail)}
              >
                Edit Exam
              </button>
              <button
                type="button"
                className="btn btn-small btn-secondary"
                onClick={() => onSelectExamDetail(null)}
              >
                Close
              </button>
            </div>
          </div>

          {selectedExamDetail.description && (
            <p className="page-subtitle">{selectedExamDetail.description}</p>
          )}

          <div>
            <h3>Questions ({selectedExamDetail.questions.length})</h3>
            {selectedExamDetail.questions.length === 0 ? (
              <p className="page-subtitle">No questions attached yet.</p>
            ) : (
              <ol className="detail-list">
                {selectedExamDetail.questions.map((item) => (
                  <li key={item.question.id}>
                    <strong>{item.question.prompt}</strong> ({item.question.marks} marks ·{' '}
                    {item.question.difficulty} · Answer: {item.question.correctOption})
                  </li>
                ))}
              </ol>
            )}
          </div>

          <div>
            <h3>Assigned Students ({selectedExamDetail.assignedStudents.length})</h3>
            {selectedExamDetail.assignedStudents.length === 0 ? (
              <p className="page-subtitle">No students assigned yet. Click Edit Exam to assign students.</p>
            ) : (
              <ul className="detail-list">
                {selectedExamDetail.assignedStudents.map((s) => (
                  <li key={s.id}>
                    {s.studentName} ({s.studentEmail}) — <strong>{s.status}</strong>
                  </li>
                ))}
              </ul>
            )}
          </div>
        </div>
      )}
    </div>
  );
}
