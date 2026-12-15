const API_BASE_URL = (import.meta.env.VITE_API_BASE_URL || 'http://localhost:5093').replace(/\/$/, '');
const TOKEN_STORAGE_KEY = 'examsphere_jwt';

export class ApiError extends Error {
  constructor(message, status, errors = null) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
    this.errors = errors;
  }
}

export function getStoredToken() {
  try {
    return localStorage.getItem(TOKEN_STORAGE_KEY);
  } catch {
    return null;
  }
}

export function setStoredToken(token) {
  try {
    if (token) {
      localStorage.setItem(TOKEN_STORAGE_KEY, token);
    } else {
      localStorage.removeItem(TOKEN_STORAGE_KEY);
    }
  } catch {
    // Ignore storage errors in restricted environments
  }
}

let unauthorizedHandler = null;

export function setUnauthorizedHandler(handler) {
  unauthorizedHandler = handler;
}

async function request(path, options = {}) {
  const token = getStoredToken();
  const headers = {
    ...(options.body ? { 'Content-Type': 'application/json' } : {}),
    ...(token ? { Authorization: `Bearer ${token}` } : {}),
    ...options.headers,
  };

  let response;
  try {
    response = await fetch(`${API_BASE_URL}${path}`, {
      ...options,
      headers,
    });
  } catch {
    throw new ApiError(
      'Unable to reach the ExamSphere server. Please check your network connection and ensure the API is running.',
      0
    );
  }

  let payload = null;
  const contentType = response.headers.get('content-type') || '';
  if (contentType.includes('application/json')) {
    try {
      payload = await response.json();
    } catch {
      payload = null;
    }
  }

  if (!response.ok) {
    if (response.status === 401 && !options.skipAuthReset && unauthorizedHandler) {
      unauthorizedHandler();
    }

    const message =
      payload?.message ||
      (response.status === 401
        ? 'Your session has expired. Please sign in again.'
        : response.status === 403
          ? 'You do not have permission to perform this action.'
          : `Request failed with status ${response.status}.`);

    throw new ApiError(message, response.status, payload?.errors || null);
  }

  return payload;
}

export const api = {
  login: (email, password) =>
    request('/api/auth/login', {
      method: 'POST',
      body: JSON.stringify({ email, password }),
      skipAuthReset: true,
    }),

  getMe: () => request('/api/auth/me'),

  getHealth: () => request('/api/health', { skipAuthReset: true }),

  getAssignedExams: () => request('/api/examinations/assigned'),

  getMyResults: () => request('/api/results/my'),

  startAttempt: (examinationId) =>
    request(`/api/examinations/${examinationId}/attempts/start`, {
      method: 'POST',
    }),

  getAttemptByExam: (examinationId) =>
    request(`/api/examinations/${examinationId}/attempt`),

  getAttempt: (attemptId) =>
    request(`/api/attempts/${attemptId}`),

  saveAnswer: (attemptId, questionId, selectedOption) =>
    request(`/api/attempts/${attemptId}/answers`, {
      method: 'PUT',
      body: JSON.stringify({ questionId, selectedOption }),
    }),

  submitAttempt: (attemptId) =>
    request(`/api/attempts/${attemptId}/submit`, {
      method: 'POST',
    }),

  getAttemptResult: (attemptId) =>
    request(`/api/attempts/${attemptId}/result`),

  logActivity: (
    attemptId,
    eventType,
    details = null,
    clientEventId = null,
    durationSeconds = null
  ) =>
    request(`/api/attempts/${attemptId}/activity`, {
      method: 'POST',
      body: JSON.stringify({ eventType, details, clientEventId, durationSeconds }),
    }),

  logActivityBatch: (attemptId, events) =>
    request(`/api/attempts/${attemptId}/activity/batch`, {
      method: 'POST',
      body: JSON.stringify({ events }),
    }),

  getSubjects: () => request('/api/subjects'),

  createSubject: (data) =>
    request('/api/subjects', {
      method: 'POST',
      body: JSON.stringify(data),
    }),

  updateSubject: (id, data) =>
    request(`/api/subjects/${id}`, {
      method: 'PUT',
      body: JSON.stringify(data),
    }),

  deleteSubject: (id) =>
    request(`/api/subjects/${id}`, {
      method: 'DELETE',
    }),

  getQuestions: (subjectId = null) =>
    request(subjectId ? `/api/questions?subjectId=${encodeURIComponent(subjectId)}` : '/api/questions'),

  createQuestion: (data) =>
    request('/api/questions', {
      method: 'POST',
      body: JSON.stringify(data),
    }),

  updateQuestion: (id, data) =>
    request(`/api/questions/${id}`, {
      method: 'PUT',
      body: JSON.stringify(data),
    }),

  deleteQuestion: (id) =>
    request(`/api/questions/${id}`, {
      method: 'DELETE',
    }),

  getExaminations: () => request('/api/examinations'),

  getExaminationDetail: (id) => request(`/api/examinations/${id}`),

  createExamination: (data) =>
    request('/api/examinations', {
      method: 'POST',
      body: JSON.stringify(data),
    }),

  updateExamination: (id, data) =>
    request(`/api/examinations/${id}`, {
      method: 'PUT',
      body: JSON.stringify(data),
    }),

  setExaminationPublished: (id, isPublished) =>
    request(`/api/examinations/${id}/publish`, {
      method: 'PATCH',
      body: JSON.stringify({ isPublished }),
    }),

  deleteExamination: (id) =>
    request(`/api/examinations/${id}`, {
      method: 'DELETE',
    }),

  getActiveStudents: () => request('/api/examinations/students'),

  assignStudents: (id, studentIds) =>
    request(`/api/examinations/${id}/assignments`, {
      method: 'POST',
      body: JSON.stringify({ studentIds }),
    }),

  unassignStudent: (id, studentId) =>
    request(`/api/examinations/${id}/assignments/${studentId}`, {
      method: 'DELETE',
    }),

  getExamResults: (examinationId) => request(`/api/examinations/${examinationId}/results`),

  getExamActivityLogs: (examinationId, filters = {}) => {
    const params = new URLSearchParams();
    if (filters.studentId) params.set('studentId', filters.studentId);
    if (filters.eventType) params.set('eventType', filters.eventType);
    if (filters.reviewStatus) params.set('reviewStatus', filters.reviewStatus);
    if (filters.fromUtc) params.set('fromUtc', filters.fromUtc);
    if (filters.toUtc) params.set('toUtc', filters.toUtc);
    if (filters.page) params.set('page', String(filters.page));
    if (filters.pageSize) params.set('pageSize', String(filters.pageSize));
    const qs = params.toString();
    return request(`/api/examinations/${examinationId}/activity${qs ? `?${qs}` : ''}`);
  },

  reviewActivityLog: (examinationId, logId, newStatus, notes = null) =>
    request(`/api/examinations/${examinationId}/activity/${logId}/review`, {
      method: 'PATCH',
      body: JSON.stringify({ newStatus, notes }),
    }),

  downloadExamActivityCsv: async (examinationId) => {
    const token = getStoredToken();
    const response = await fetch(
      `${API_BASE_URL}/api/examinations/${examinationId}/activity/export`,
      {
        headers: token ? { Authorization: `Bearer ${token}` } : {},
      }
    );
    if (!response.ok) {
      throw new ApiError('Failed to export monitoring report.', response.status);
    }
    const blob = await response.blob();
    const url = URL.createObjectURL(blob);
    const link = document.createElement('a');
    link.href = url;
    link.download = `examsphere-activity-${examinationId}.csv`;
    document.body.appendChild(link);
    link.click();
    link.remove();
    URL.revokeObjectURL(url);
  },

  getExamActivitySummary: (examinationId) =>
    request(`/api/examinations/${examinationId}/activity/summary`),

  getAdminCheck: () => request('/api/auth/admin-check'),

  getUsers: (role = null, isActive = null) => {
    const params = new URLSearchParams();
    if (role) params.set('role', role);
    if (isActive !== null && isActive !== undefined && isActive !== '') {
      params.set('isActive', String(isActive));
    }
    const qs = params.toString();
    return request(`/api/users${qs ? `?${qs}` : ''}`);
  },

  createUser: (data) =>
    request('/api/users', {
      method: 'POST',
      body: JSON.stringify(data),
    }),

  updateUser: (id, data) =>
    request(`/api/users/${id}`, {
      method: 'PUT',
      body: JSON.stringify(data),
    }),

  setUserStatus: (id, isActive) =>
    request(`/api/users/${id}/status`, {
      method: 'PATCH',
      body: JSON.stringify({ isActive }),
    }),
};
