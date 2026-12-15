import { useState } from 'react';
import { api } from '../../api/client';

export default function ExaminerQuestionBankView({
  subjects,
  questions,
  onDataChanged,
}) {
  const [filterSubjectId, setFilterSubjectId] = useState('');
  const [showAddSubject, setShowAddSubject] = useState(false);
  const [subjectName, setSubjectName] = useState('');
  const [subjectCode, setSubjectCode] = useState('');
  const [subjectDesc, setSubjectDesc] = useState('');
  const [subjectSaving, setSubjectSaving] = useState(false);

  const [subjectId, setSubjectId] = useState(() => subjects[0]?.id || '');
  const [prompt, setPrompt] = useState('');
  const [optionA, setOptionA] = useState('');
  const [optionB, setOptionB] = useState('');
  const [optionC, setOptionC] = useState('');
  const [optionD, setOptionD] = useState('');
  const [correctOption, setCorrectOption] = useState('A');
  const [marks, setMarks] = useState(5);
  const [difficulty, setDifficulty] = useState('Medium');

  const [saving, setSaving] = useState(false);
  const [deletingId, setDeletingId] = useState(null);
  const [error, setError] = useState('');
  const [success, setSuccess] = useState('');

  const effectiveSubjectId = subjectId || subjects[0]?.id || '';

  const visibleQuestions = filterSubjectId
    ? questions.filter((q) => q.subjectId === filterSubjectId)
    : questions;

  async function handleCreateSubject(e) {
    e.preventDefault();
    setError('');
    setSuccess('');

    if (!subjectName.trim() || !subjectCode.trim()) {
      setError('Subject name and code are required.');
      return;
    }

    setSubjectSaving(true);
    try {
      const created = await api.createSubject({
        name: subjectName.trim(),
        code: subjectCode.trim(),
        description: subjectDesc.trim() || null,
      });
      setSubjectName('');
      setSubjectCode('');
      setSubjectDesc('');
      setShowAddSubject(false);
      setSubjectId(created.id);
      setSuccess(`Subject "${created.name}" (${created.code}) created.`);
      await onDataChanged();
    } catch (err) {
      setError(err.message || 'Failed to create subject.');
    } finally {
      setSubjectSaving(false);
    }
  }

  async function handleCreateQuestion(e) {
    e.preventDefault();
    setError('');
    setSuccess('');

    if (!effectiveSubjectId) {
      setError('Please select or create a subject first.');
      return;
    }

    if (
      !prompt.trim() ||
      !optionA.trim() ||
      !optionB.trim() ||
      !optionC.trim() ||
      !optionD.trim()
    ) {
      setError('Question prompt and all four MCQ options (A, B, C, D) are required.');
      return;
    }

    const numericMarks = Number(marks);
    if (!Number.isInteger(numericMarks) || numericMarks < 1 || numericMarks > 100) {
      setError('Marks must be a whole number between 1 and 100.');
      return;
    }

    setSaving(true);
    try {
      await api.createQuestion({
        subjectId: effectiveSubjectId,
        prompt: prompt.trim(),
        optionA: optionA.trim(),
        optionB: optionB.trim(),
        optionC: optionC.trim(),
        optionD: optionD.trim(),
        correctOption,
        marks: numericMarks,
        difficulty,
      });
      setPrompt('');
      setOptionA('');
      setOptionB('');
      setOptionC('');
      setOptionD('');
      setCorrectOption('A');
      setMarks(5);
      setDifficulty('Medium');
      setSuccess('Question added to your question bank.');
      await onDataChanged();
    } catch (err) {
      setError(err.message || 'Failed to create question.');
    } finally {
      setSaving(false);
    }
  }

  async function handleDeleteQuestion(id) {
    setError('');
    setSuccess('');
    setDeletingId(id);
    try {
      await api.deleteQuestion(id);
      setSuccess('Question deleted.');
      await onDataChanged();
    } catch (err) {
      setError(err.message || 'Unable to delete question.');
    } finally {
      setDeletingId(null);
    }
  }

  return (
    <div className="examiner-stack">
      <div className="section-header">
        <div>
          <h1 className="page-title">Question Bank</h1>
          <p className="page-subtitle">
            Create and manage your 4-option MCQ questions and subjects.
          </p>
        </div>
        <button
          type="button"
          className="btn btn-secondary"
          onClick={() => setShowAddSubject((prev) => !prev)}
        >
          {showAddSubject ? 'Close Subject Form' : '+ New Subject'}
        </button>
      </div>

      {error && (
        <div className="alert alert-danger" role="alert">
          {error}
        </div>
      )}

      {success && (
        <div className="alert alert-warning" role="status">
          {success}
        </div>
      )}

      {showAddSubject && (
        <form className="card form-section" onSubmit={handleCreateSubject}>
          <h2 className="panel-heading">Add Subject</h2>
          <div className="form-grid">
            <div className="field">
              <label htmlFor="sub-name">Subject Name *</label>
              <input
                id="sub-name"
                value={subjectName}
                onChange={(e) => setSubjectName(e.target.value)}
                placeholder="e.g. Computer Networks"
                disabled={subjectSaving}
                required
              />
            </div>
            <div className="field">
              <label htmlFor="sub-code">Subject Code *</label>
              <input
                id="sub-code"
                value={subjectCode}
                onChange={(e) => setSubjectCode(e.target.value)}
                placeholder="e.g. CS301"
                disabled={subjectSaving}
                required
              />
            </div>
          </div>
          <div className="field">
            <label htmlFor="sub-desc">Description</label>
            <input
              id="sub-desc"
              value={subjectDesc}
              onChange={(e) => setSubjectDesc(e.target.value)}
              placeholder="Optional short description"
              disabled={subjectSaving}
            />
          </div>
          <div className="form-actions">
            <button type="submit" className="btn btn-primary" disabled={subjectSaving}>
              {subjectSaving ? 'Creating...' : 'Create Subject'}
            </button>
          </div>
        </form>
      )}

      <form className="card form-section" onSubmit={handleCreateQuestion}>
        <h2 className="panel-heading">Add MCQ Question</h2>

        <div className="form-grid">
          <div className="field">
            <label htmlFor="q-subject">Subject *</label>
            <select
              id="q-subject"
              value={effectiveSubjectId}
              onChange={(e) => setSubjectId(e.target.value)}
              disabled={saving || subjects.length === 0}
              required
            >
              {subjects.length === 0 ? (
                <option value="">No subjects available — create one above</option>
              ) : (
                subjects.map((s) => (
                  <option key={s.id} value={s.id}>
                    {s.name} ({s.code})
                  </option>
                ))
              )}
            </select>
          </div>

          <div className="field">
            <label htmlFor="q-difficulty">Difficulty *</label>
            <select
              id="q-difficulty"
              value={difficulty}
              onChange={(e) => setDifficulty(e.target.value)}
              disabled={saving}
            >
              <option value="Easy">Easy</option>
              <option value="Medium">Medium</option>
              <option value="Hard">Hard</option>
            </select>
          </div>

          <div className="field">
            <label htmlFor="q-marks">Marks (1–100) *</label>
            <input
              id="q-marks"
              type="number"
              min={1}
              max={100}
              value={marks}
              onChange={(e) => setMarks(e.target.value)}
              disabled={saving}
              required
            />
          </div>

          <div className="field">
            <label htmlFor="q-correct">Correct Option *</label>
            <select
              id="q-correct"
              value={correctOption}
              onChange={(e) => setCorrectOption(e.target.value)}
              disabled={saving}
            >
              <option value="A">Option A</option>
              <option value="B">Option B</option>
              <option value="C">Option C</option>
              <option value="D">Option D</option>
            </select>
          </div>
        </div>

        <div className="field">
          <label htmlFor="q-prompt">Question Prompt *</label>
          <textarea
            id="q-prompt"
            rows={3}
            value={prompt}
            onChange={(e) => setPrompt(e.target.value)}
            placeholder="Enter the MCQ question text..."
            disabled={saving}
            required
          />
        </div>

        <div className="form-grid">
          <div className="field">
            <label htmlFor="q-opt-a">Option A *</label>
            <input
              id="q-opt-a"
              value={optionA}
              onChange={(e) => setOptionA(e.target.value)}
              disabled={saving}
              required
            />
          </div>
          <div className="field">
            <label htmlFor="q-opt-b">Option B *</label>
            <input
              id="q-opt-b"
              value={optionB}
              onChange={(e) => setOptionB(e.target.value)}
              disabled={saving}
              required
            />
          </div>
          <div className="field">
            <label htmlFor="q-opt-c">Option C *</label>
            <input
              id="q-opt-c"
              value={optionC}
              onChange={(e) => setOptionC(e.target.value)}
              disabled={saving}
              required
            />
          </div>
          <div className="field">
            <label htmlFor="q-opt-d">Option D *</label>
            <input
              id="q-opt-d"
              value={optionD}
              onChange={(e) => setOptionD(e.target.value)}
              disabled={saving}
              required
            />
          </div>
        </div>

        <div className="form-actions">
          <button
            type="submit"
            className="btn btn-primary"
            disabled={saving || subjects.length === 0}
          >
            {saving ? 'Saving Question...' : 'Add Question'}
          </button>
        </div>
      </form>

      <div className="card">
        <div className="section-header" style={{ marginBottom: '1rem' }}>
          <h2 className="panel-heading" style={{ margin: 0 }}>
            My Questions ({visibleQuestions.length})
          </h2>
          <select
            aria-label="Filter questions by subject"
            className="filter-select"
            value={filterSubjectId}
            onChange={(e) => setFilterSubjectId(e.target.value)}
          >
            <option value="">All Subjects</option>
            {subjects.map((s) => (
              <option key={s.id} value={s.id}>
                {s.name} ({s.code})
              </option>
            ))}
          </select>
        </div>

        {visibleQuestions.length === 0 ? (
          <p className="page-subtitle">No questions found for the selected filter.</p>
        ) : (
          <div className="table-wrap">
            <table className="data-table">
              <thead>
                <tr>
                  <th>Prompt</th>
                  <th>Subject</th>
                  <th>Difficulty</th>
                  <th>Marks</th>
                  <th>Answer</th>
                  <th>Actions</th>
                </tr>
              </thead>
              <tbody>
                {visibleQuestions.map((q) => (
                  <tr key={q.id}>
                    <td>{q.prompt}</td>
                    <td>{q.subjectName}</td>
                    <td>{q.difficulty}</td>
                    <td>{q.marks}</td>
                    <td>
                      <span className="status-pill status-info">Option {q.correctOption}</span>
                    </td>
                    <td>
                      <button
                        type="button"
                        className="btn btn-small btn-secondary"
                        onClick={() => handleDeleteQuestion(q.id)}
                        disabled={deletingId === q.id}
                      >
                        {deletingId === q.id ? 'Deleting...' : 'Delete'}
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>
    </div>
  );
}
