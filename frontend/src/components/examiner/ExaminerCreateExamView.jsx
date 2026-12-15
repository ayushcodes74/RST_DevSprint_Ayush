import { useMemo, useState } from 'react';
import { api } from '../../api/client';

function toLocalDateTimeInput(isoString) {
  if (!isoString) return '';
  const date = new Date(isoString);
  if (Number.isNaN(date.getTime())) return '';
  const pad = (n) => String(n).padStart(2, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
}

export default function ExaminerCreateExamView({
  subjects,
  questions,
  students,
  editingExam = null,
  onSaved,
  onCancel,
}) {
  const isEditing = Boolean(editingExam);

  const [title, setTitle] = useState(editingExam?.title || '');
  const [description, setDescription] = useState(editingExam?.description || '');
  const [subjectId, setSubjectId] = useState(editingExam?.subjectId || subjects[0]?.id || '');
  const [durationMinutes, setDurationMinutes] = useState(
    editingExam?.durationMinutes != null ? String(editingExam.durationMinutes) : '30'
  );
  const [passingMarks, setPassingMarks] = useState(
    editingExam?.passingMarks != null ? String(editingExam.passingMarks) : '0'
  );
  const [startsAtLocal, setStartsAtLocal] = useState(
    toLocalDateTimeInput(editingExam?.startsAtUtc)
  );
  const [endsAtLocal, setEndsAtLocal] = useState(toLocalDateTimeInput(editingExam?.endsAtUtc));
  const [isPublished, setIsPublished] = useState(Boolean(editingExam?.isPublished));
  const [requireCameraMonitoring, setRequireCameraMonitoring] = useState(
    Boolean(editingExam?.requireCameraMonitoring)
  );

  const [selectedQuestionIds, setSelectedQuestionIds] = useState(() =>
    editingExam?.questions ? editingExam.questions.map((q) => q.question.id) : []
  );

  const [selectedStudentIds, setSelectedStudentIds] = useState(() =>
    editingExam?.assignedStudents ? editingExam.assignedStudents.map((s) => s.studentId) : []
  );

  const [saving, setSaving] = useState(false);
  const [error, setError] = useState('');

  const effectiveSubjectId = subjectId || subjects[0]?.id || '';

  const subjectQuestions = useMemo(
    () => questions.filter((q) => q.subjectId === effectiveSubjectId),
    [questions, effectiveSubjectId]
  );

  const questionById = useMemo(
    () => new Map(subjectQuestions.map((q) => [q.id, q])),
    [subjectQuestions]
  );

  const selectedQuestions = useMemo(
    () => selectedQuestionIds.map((id) => questionById.get(id)).filter(Boolean),
    [selectedQuestionIds, questionById]
  );

  const calculatedTotalMarks = useMemo(
    () => selectedQuestions.reduce((sum, q) => sum + (q.marks || 0), 0),
    [selectedQuestions]
  );

  function handleSubjectChange(nextSubjectId) {
    setSubjectId(nextSubjectId);
    // Keep only questions that belong to the newly chosen subject
    const allowedIds = new Set(
      questions.filter((q) => q.subjectId === nextSubjectId).map((q) => q.id)
    );
    setSelectedQuestionIds((prev) => prev.filter((id) => allowedIds.has(id)));
  }

  function toggleQuestion(questionId) {
    setSelectedQuestionIds((prev) =>
      prev.includes(questionId) ? prev.filter((id) => id !== questionId) : [...prev, questionId]
    );
  }

  function removeQuestion(questionId) {
    setSelectedQuestionIds((prev) => prev.filter((id) => id !== questionId));
  }

  function toggleStudent(studentId) {
    setSelectedStudentIds((prev) =>
      prev.includes(studentId) ? prev.filter((id) => id !== studentId) : [...prev, studentId]
    );
  }

  async function handleSubmit(e) {
    e.preventDefault();
    if (saving) return;
    setError('');

    if (!title.trim()) {
      setError('Examination title is required.');
      return;
    }

    if (!effectiveSubjectId) {
      setError('Please select a subject (or create one in Question Bank first).');
      return;
    }

    let parsedDuration = null;
    if (durationMinutes.trim() !== '') {
      const n = Number(durationMinutes);
      if (!Number.isInteger(n) || n < 1 || n > 600) {
        setError('Duration must be a whole number between 1 and 600 minutes, or left blank.');
        return;
      }
      parsedDuration = n;
    }

    const parsedPassing = Number(passingMarks);
    if (!Number.isInteger(parsedPassing) || parsedPassing < 0) {
      setError('Passing marks must be 0 or greater.');
      return;
    }

    if (parsedPassing > calculatedTotalMarks) {
      setError(
        `Passing marks (${parsedPassing}) cannot exceed total marks (${calculatedTotalMarks}) from selected questions.`
      );
      return;
    }

    const startsAtUtc = startsAtLocal ? new Date(startsAtLocal).toISOString() : null;
    const endsAtUtc = endsAtLocal ? new Date(endsAtLocal).toISOString() : null;

    if (startsAtUtc && endsAtUtc && new Date(endsAtUtc) <= new Date(startsAtUtc)) {
      setError('Scheduled end time must be later than start time.');
      return;
    }

    if (isPublished && selectedQuestions.length === 0) {
      setError('Select at least one question before publishing an examination.');
      return;
    }

    setSaving(true);
    try {
      const validQuestionIds = selectedQuestions.map((q) => q.id);

      let result;
      if (isEditing) {
        result = await api.updateExamination(editingExam.id, {
          title: title.trim(),
          description: description.trim() || null,
          subjectId: effectiveSubjectId,
          questionIds: validQuestionIds,
          totalMarks: calculatedTotalMarks,
          passingMarks: parsedPassing,
          startsAtUtc,
          endsAtUtc,
          durationMinutes: parsedDuration,
          isPublished,
          requireCameraMonitoring,
        });

        // Sync student assignments if changed during edit
        const existingAssigned = new Set(
          (editingExam.assignedStudents || []).map((s) => s.studentId)
        );
        const desiredAssigned = new Set(selectedStudentIds);
        const toAdd = selectedStudentIds.filter((id) => !existingAssigned.has(id));
        const toRemove = [...existingAssigned].filter((id) => !desiredAssigned.has(id));

        if (toAdd.length > 0) {
          await api.assignStudents(editingExam.id, toAdd);
        }
        for (const sid of toRemove) {
          await api.unassignStudent(editingExam.id, sid);
        }
        result = await api.getExaminationDetail(editingExam.id);
      } else {
        result = await api.createExamination({
          title: title.trim(),
          description: description.trim() || null,
          subjectId: effectiveSubjectId,
          questionIds: validQuestionIds,
          totalMarks: calculatedTotalMarks,
          passingMarks: parsedPassing,
          startsAtUtc,
          endsAtUtc,
          durationMinutes: parsedDuration,
          isPublished,
          requireCameraMonitoring,
          assignedStudentIds: selectedStudentIds,
        });
      }

      await onSaved(result);
    } catch (err) {
      setError(err.message || 'Failed to save examination.');
    } finally {
      setSaving(false);
    }
  }

  return (
    <div className="examiner-stack">
      <div className="section-header">
        <div>
          <h1 className="page-title">
            {isEditing ? `Edit Examination: ${editingExam.title}` : 'Create Examination'}
          </h1>
          <p className="page-subtitle">
            Configure exam details, select questions from your bank, and assign students.
          </p>
        </div>
        {onCancel && (
          <button type="button" className="btn btn-secondary" onClick={onCancel} disabled={saving}>
            Cancel
          </button>
        )}
      </div>

      {error && (
        <div className="alert alert-danger" role="alert">
          {error}
        </div>
      )}

      <form className="examiner-stack" onSubmit={handleSubmit}>
        <div className="card form-section">
          <h2 className="panel-heading">Examination Details</h2>

          <div className="form-grid">
            <div className="field">
              <label htmlFor="exam-title">Title *</label>
              <input
                id="exam-title"
                value={title}
                onChange={(e) => setTitle(e.target.value)}
                placeholder="e.g. Midterm Assessment — CS101"
                disabled={saving}
                required
              />
            </div>

            <div className="field">
              <label htmlFor="exam-subject">Subject *</label>
              <select
                id="exam-subject"
                value={effectiveSubjectId}
                onChange={(e) => handleSubjectChange(e.target.value)}
                disabled={saving || subjects.length === 0}
                required
              >
                {subjects.length === 0 ? (
                  <option value="">No subjects found — create one in Question Bank</option>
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
              <label htmlFor="exam-duration">Duration (Minutes, optional)</label>
              <input
                id="exam-duration"
                type="number"
                min={1}
                max={600}
                value={durationMinutes}
                onChange={(e) => setDurationMinutes(e.target.value)}
                placeholder="Leave blank for untimed"
                disabled={saving}
              />
            </div>

            <div className="field">
              <label htmlFor="exam-passing">Passing Marks *</label>
              <input
                id="exam-passing"
                type="number"
                min={0}
                max={1000}
                value={passingMarks}
                onChange={(e) => setPassingMarks(e.target.value)}
                disabled={saving}
                required
              />
            </div>

            <div className="field">
              <label htmlFor="exam-start">Scheduled Start (Local Time, optional)</label>
              <input
                id="exam-start"
                type="datetime-local"
                value={startsAtLocal}
                onChange={(e) => setStartsAtLocal(e.target.value)}
                disabled={saving}
              />
            </div>

            <div className="field">
              <label htmlFor="exam-end">Scheduled End (Local Time, optional)</label>
              <input
                id="exam-end"
                type="datetime-local"
                value={endsAtLocal}
                onChange={(e) => setEndsAtLocal(e.target.value)}
                disabled={saving}
              />
            </div>
          </div>

          <div className="field">
            <label htmlFor="exam-desc">Description / Instructions</label>
            <textarea
              id="exam-desc"
              rows={2}
              value={description}
              onChange={(e) => setDescription(e.target.value)}
              placeholder="Optional instructions or scope for students"
              disabled={saving}
            />
          </div>

          <div className="exam-summary-bar">
            <span>
              Selected Questions: <strong>{selectedQuestions.length}</strong>
            </span>
            <span>
              Calculated Total Marks: <strong>{calculatedTotalMarks}</strong>
            </span>
            <label className="checkbox-label">
              <input
                type="checkbox"
                checked={isPublished}
                onChange={(e) => setIsPublished(e.target.checked)}
                disabled={saving}
              />
              Publish immediately
            </label>
            <label className="checkbox-label">
              <input
                type="checkbox"
                checked={requireCameraMonitoring}
                onChange={(e) => setRequireCameraMonitoring(e.target.checked)}
                disabled={saving}
              />
              Require camera monitoring
            </label>
          </div>
        </div>

        <div className="card form-section">
          <h2 className="panel-heading">
            Select Questions ({subjectQuestions.length} available in selected subject)
          </h2>

          {subjectQuestions.length === 0 ? (
            <p className="page-subtitle">
              No questions exist for this subject yet. Add questions in the Question Bank tab first.
            </p>
          ) : (
            <div className="selection-list">
              {subjectQuestions.map((q) => {
                const checked = selectedQuestionIds.includes(q.id);
                return (
                  <label
                    key={q.id}
                    className={`selection-item ${checked ? 'selection-item-active' : ''}`}
                  >
                    <input
                      type="checkbox"
                      checked={checked}
                      onChange={() => toggleQuestion(q.id)}
                      disabled={saving}
                    />
                    <div className="selection-content">
                      <span className="selection-title">{q.prompt}</span>
                      <span className="selection-meta">
                        {q.difficulty} · {q.marks} marks · Answer: {q.correctOption}
                      </span>
                    </div>
                  </label>
                );
              })}
            </div>
          )}

          {selectedQuestions.length > 0 && (
            <div className="selected-review">
              <h3>Selected Questions Order ({selectedQuestions.length})</h3>
              <ul className="selected-order-list">
                {selectedQuestions.map((q, idx) => (
                  <li key={q.id}>
                    <span>
                      <strong>#{idx + 1}</strong> {q.prompt} ({q.marks} marks)
                    </span>
                    <button
                      type="button"
                      className="btn btn-small btn-secondary"
                      onClick={() => removeQuestion(q.id)}
                      disabled={saving}
                    >
                      Remove
                    </button>
                  </li>
                ))}
              </ul>
            </div>
          )}
        </div>

        <div className="card form-section">
          <h2 className="panel-heading">
            Assign Students ({selectedStudentIds.length} selected)
          </h2>

          {students.length === 0 ? (
            <p className="page-subtitle">No active student accounts found.</p>
          ) : (
            <div className="selection-list">
              {students.map((st) => {
                const checked = selectedStudentIds.includes(st.id);
                return (
                  <label
                    key={st.id}
                    className={`selection-item ${checked ? 'selection-item-active' : ''}`}
                  >
                    <input
                      type="checkbox"
                      checked={checked}
                      onChange={() => toggleStudent(st.id)}
                      disabled={saving}
                    />
                    <div className="selection-content">
                      <span className="selection-title">{st.fullName}</span>
                      <span className="selection-meta">{st.email}</span>
                    </div>
                  </label>
                );
              })}
            </div>
          )}
        </div>

        <div className="form-actions">
          {onCancel && (
            <button type="button" className="btn btn-secondary" onClick={onCancel} disabled={saving}>
              Cancel
            </button>
          )}
          <button type="submit" className="btn btn-primary" disabled={saving || subjects.length === 0}>
            {saving
              ? isEditing
                ? 'Updating Examination...'
                : 'Creating Examination...'
              : isEditing
                ? 'Save Examination Changes'
                : 'Create Examination'}
          </button>
        </div>
      </form>
    </div>
  );
}
