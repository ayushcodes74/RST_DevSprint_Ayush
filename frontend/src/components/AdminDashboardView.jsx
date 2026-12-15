import { useCallback, useEffect, useState } from 'react';
import { api } from '../api/client';

export default function AdminDashboardView() {
  const [adminStatus, setAdminStatus] = useState('');
  const [examinations, setExaminations] = useState([]);
  const [subjects, setSubjects] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  const loadAdminData = useCallback(async () => {
    setLoading(true);
    setError('');
    try {
      const [check, examList, subjectList] = await Promise.all([
        api.getAdminCheck(),
        api.getExaminations(),
        api.getSubjects(),
      ]);
      setAdminStatus(check?.message || 'Admin authorization verified.');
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

  return (
    <section className="page-container" aria-labelledby="admin-heading">
      <div className="section-header">
        <div>
          <h1 id="admin-heading" className="page-title">
            Admin Dashboard
          </h1>
          <p className="page-subtitle">
            System-wide examination overview and administrative verification.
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

      {adminStatus && !error && (
        <div className="alert alert-warning" role="status">
          <span>
            <strong>Verified:</strong> {adminStatus}
          </span>
        </div>
      )}

      <div className="stats-grid">
        <div className="card stat-card">
          <span className="stat-label">Total Subjects</span>
          <strong className="stat-value">{loading ? '—' : subjects.length}</strong>
        </div>
        <div className="card stat-card">
          <span className="stat-label">Total Examinations</span>
          <strong className="stat-value">{loading ? '—' : examinations.length}</strong>
        </div>
        <div className="card stat-card">
          <span className="stat-label">Published Examinations</span>
          <strong className="stat-value">
            {loading ? '—' : examinations.filter((e) => e.isPublished).length}
          </strong>
        </div>
      </div>

      <div className="card" style={{ marginTop: '1.25rem' }}>
        <h2 className="panel-heading">User Management Status</h2>
        <p className="page-subtitle">
          Admin user-management API endpoints (listing, creating, or deactivating user accounts)
          are not implemented in the backend yet. Existing examination, subject, result, and
          monitoring endpoints are active and accessible via the API.
        </p>
      </div>
    </section>
  );
}
