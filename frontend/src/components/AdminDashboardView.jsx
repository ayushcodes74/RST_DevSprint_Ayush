import { useCallback, useEffect, useState } from 'react';
import { api } from '../api/client';
import { formatDateTime } from '../utils/examUtils';

export default function AdminDashboardView({ currentUser }) {
  const [users, setUsers] = useState([]);
  const [examinations, setExaminations] = useState([]);
  const [subjects, setSubjects] = useState([]);
  const [roleFilter, setRoleFilter] = useState('');
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');

  // Create user form state
  const [fullName, setFullName] = useState('');
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [role, setRole] = useState('Student');
  const [isActive, setIsActive] = useState(true);
  const [creating, setCreating] = useState(false);

  // Inline edit state
  const [editingId, setEditingId] = useState(null);
  const [editName, setEditName] = useState('');
  const [editEmail, setEditEmail] = useState('');
  const [editRole, setEditRole] = useState('Student');
  const [editPassword, setEditPassword] = useState('');
  const [savingId, setSavingId] = useState(null);

  const loadAdminData = useCallback(async () => {
    setLoading(true);
    setError('');
    try {
      const [userList, examList, subjectList] = await Promise.all([
        api.getUsers(),
        api.getExaminations(),
        api.getSubjects(),
      ]);
      setUsers(userList);
      setExaminations(examList);
      setSubjects(subjectList);
    } catch (err) {
      setError(err.message || 'Failed to load admin dashboard data.');
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    loadAdminData();
  }, [loadAdminData]);

  async function handleCreateUser(e) {
    e.preventDefault();
    setError('');
    setNotice('');

    if (!fullName.trim() || !email.trim() || !password) {
      setError('Full name, email, and password are required.');
      return;
    }

    if (password.length < 6) {
      setError('Password must be at least 6 characters.');
      return;
    }

    setCreating(true);
    try {
      const created = await api.createUser({
        fullName: fullName.trim(),
        email: email.trim(),
        password,
        role,
        isActive,
      });
      setFullName('');
      setEmail('');
      setPassword('');
      setRole('Student');
      setIsActive(true);
      setNotice(`Created ${created.role} account for ${created.email}.`);
      await loadAdminData();
    } catch (err) {
      setError(err.message || 'Failed to create user.');
    } finally {
      setCreating(false);
    }
  }

  function startEdit(u) {
    setEditingId(u.id);
    setEditName(u.fullName);
    setEditEmail(u.email);
    setEditRole(u.role);
    setEditPassword('');
  }

  async function handleSaveEdit(userId) {
    setError('');
    setNotice('');

    if (!editName.trim() || !editEmail.trim()) {
      setError('Full name and email are required.');
      return;
    }

    if (editPassword && editPassword.length < 6) {
      setError('New password must be at least 6 characters.');
      return;
    }

    setSavingId(userId);
    try {
      const updated = await api.updateUser(userId, {
        fullName: editName.trim(),
        email: editEmail.trim(),
        role: editRole,
        password: editPassword || null,
      });
      setEditingId(null);
      setNotice(`Updated user ${updated.email}.`);
      await loadAdminData();
    } catch (err) {
      setError(err.message || 'Failed to update user.');
    } finally {
      setSavingId(null);
    }
  }

  async function handleToggleActive(u) {
    setError('');
    setNotice('');
    setSavingId(u.id);
    try {
      const updated = await api.setUserStatus(u.id, !u.isActive);
      setNotice(
        updated.isActive
          ? `Reactivated ${updated.email}.`
          : `Deactivated ${updated.email}.`
      );
      await loadAdminData();
    } catch (err) {
      setError(err.message || 'Failed to update account status.');
    } finally {
      setSavingId(null);
    }
  }

  const studentCount = users.filter((u) => u.role === 'Student').length;
  const examinerCount = users.filter((u) => u.role === 'Examiner').length;
  const visibleUsers = roleFilter ? users.filter((u) => u.role === roleFilter) : users;

  return (
    <section className="page-container examiner-stack" aria-labelledby="admin-heading">
      <div className="section-header">
        <div>
          <h1 id="admin-heading" className="page-title">
            Admin Dashboard &amp; User Management
          </h1>
          <p className="page-subtitle">
            Manage ExamSphere user accounts, roles, and active status alongside system overview metrics.
          </p>
        </div>
        <button type="button" className="btn btn-secondary" onClick={loadAdminData} disabled={loading}>
          {loading ? 'Refreshing...' : 'Refresh'}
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

      <div className="stats-grid">
        <div className="card stat-card">
          <span className="stat-label">Total Students</span>
          <strong className="stat-value">{loading ? '—' : studentCount}</strong>
        </div>
        <div className="card stat-card">
          <span className="stat-label">Total Examiners</span>
          <strong className="stat-value">{loading ? '—' : examinerCount}</strong>
        </div>
        <div className="card stat-card">
          <span className="stat-label">Total Subjects</span>
          <strong className="stat-value">{loading ? '—' : subjects.length}</strong>
        </div>
        <div className="card stat-card">
          <span className="stat-label">Total Examinations</span>
          <strong className="stat-value">{loading ? '—' : examinations.length}</strong>
        </div>
      </div>

      <form className="card form-section" onSubmit={handleCreateUser}>
        <h2 className="panel-heading">Create User Account</h2>
        <div className="form-grid">
          <div className="field">
            <label htmlFor="u-name">Full Name *</label>
            <input
              id="u-name"
              value={fullName}
              onChange={(e) => setFullName(e.target.value)}
              placeholder="e.g. Jane Doe"
              disabled={creating}
              required
            />
          </div>
          <div className="field">
            <label htmlFor="u-email">Email *</label>
            <input
              id="u-email"
              type="email"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              placeholder="jane.doe@examsphere.local"
              disabled={creating}
              required
            />
          </div>
          <div className="field">
            <label htmlFor="u-password">Password (min 6 chars) *</label>
            <input
              id="u-password"
              type="password"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              placeholder="Temporary password"
              disabled={creating}
              required
            />
          </div>
          <div className="field">
            <label htmlFor="u-role">Role *</label>
            <select
              id="u-role"
              value={role}
              onChange={(e) => setRole(e.target.value)}
              disabled={creating}
            >
              <option value="Student">Student</option>
              <option value="Examiner">Examiner</option>
              <option value="Admin">Admin</option>
            </select>
          </div>
        </div>
        <div className="exam-summary-bar">
          <label className="checkbox-label">
            <input
              type="checkbox"
              checked={isActive}
              onChange={(e) => setIsActive(e.target.checked)}
              disabled={creating}
            />
            Account active immediately
          </label>
          <button type="submit" className="btn btn-primary" disabled={creating}>
            {creating ? 'Creating...' : 'Create User'}
          </button>
        </div>
      </form>

      <div className="card">
        <div className="section-header" style={{ marginBottom: '1rem' }}>
          <h2 className="panel-heading" style={{ margin: 0 }}>
            User Accounts ({visibleUsers.length})
          </h2>
          <select
            aria-label="Filter users by role"
            className="filter-select"
            value={roleFilter}
            onChange={(e) => setRoleFilter(e.target.value)}
          >
            <option value="">All Roles</option>
            <option value="Student">Student</option>
            <option value="Examiner">Examiner</option>
            <option value="Admin">Admin</option>
          </select>
        </div>

        {loading ? (
          <p className="page-subtitle">Loading users...</p>
        ) : visibleUsers.length === 0 ? (
          <p className="page-subtitle">No users match the selected filter.</p>
        ) : (
          <div className="table-wrap">
            <table className="data-table">
              <thead>
                <tr>
                  <th>Name</th>
                  <th>Email</th>
                  <th>Role</th>
                  <th>Status</th>
                  <th>Created</th>
                  <th>Actions</th>
                </tr>
              </thead>
              <tbody>
                {visibleUsers.map((u) => {
                  const isSelf = currentUser?.id === u.id;
                  const isBusy = savingId === u.id;

                  if (editingId === u.id) {
                    return (
                      <tr key={u.id}>
                        <td>
                          <input
                            aria-label="Edit full name"
                            value={editName}
                            onChange={(e) => setEditName(e.target.value)}
                            disabled={isBusy}
                          />
                        </td>
                        <td>
                          <input
                            aria-label="Edit email"
                            type="email"
                            value={editEmail}
                            onChange={(e) => setEditEmail(e.target.value)}
                            disabled={isBusy}
                          />
                        </td>
                        <td>
                          <select
                            aria-label="Edit role"
                            value={editRole}
                            onChange={(e) => setEditRole(e.target.value)}
                            disabled={isBusy || isSelf}
                          >
                            <option value="Student">Student</option>
                            <option value="Examiner">Examiner</option>
                            <option value="Admin">Admin</option>
                          </select>
                        </td>
                        <td>
                          <input
                            aria-label="Optional new password"
                            type="password"
                            placeholder="New password (optional)"
                            value={editPassword}
                            onChange={(e) => setEditPassword(e.target.value)}
                            disabled={isBusy}
                          />
                        </td>
                        <td>{formatDateTime(u.createdAtUtc)}</td>
                        <td>
                          <div className="table-actions">
                            <button
                              type="button"
                              className="btn btn-small btn-primary"
                              onClick={() => handleSaveEdit(u.id)}
                              disabled={isBusy}
                            >
                              Save
                            </button>
                            <button
                              type="button"
                              className="btn btn-small btn-secondary"
                              onClick={() => setEditingId(null)}
                              disabled={isBusy}
                            >
                              Cancel
                            </button>
                          </div>
                        </td>
                      </tr>
                    );
                  }

                  return (
                    <tr key={u.id}>
                      <td>{u.fullName}</td>
                      <td>{u.email}</td>
                      <td>
                        <span className="subject-pill">{u.role}</span>
                      </td>
                      <td>
                        <span className={`status-pill ${u.isActive ? 'status-success' : 'status-danger'}`}>
                          {u.isActive ? 'Active' : 'Deactivated'}
                        </span>
                      </td>
                      <td>{formatDateTime(u.createdAtUtc)}</td>
                      <td>
                        <div className="table-actions">
                          <button
                            type="button"
                            className="btn btn-small btn-secondary"
                            onClick={() => startEdit(u)}
                            disabled={isBusy}
                          >
                            Edit
                          </button>
                          <button
                            type="button"
                            className="btn btn-small btn-secondary"
                            onClick={() => handleToggleActive(u)}
                            disabled={isBusy || (isSelf && u.isActive)}
                            title={isSelf && u.isActive ? 'Cannot deactivate your own account' : undefined}
                          >
                            {u.isActive ? 'Deactivate' : 'Reactivate'}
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
    </section>
  );
}
