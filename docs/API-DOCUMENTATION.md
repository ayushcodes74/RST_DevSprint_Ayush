# ExamSphere API Documentation

- **Default Base URL:** `http://localhost:5093` (HTTPS profile: `https://localhost:7110`)
- **Swagger UI (Development):** `http://localhost:5093/swagger`
- **Postman Collection:** [ExamSphere.postman_collection.json](ExamSphere.postman_collection.json)

## Authentication & Authorization

All endpoints except `GET /api/health`, `POST /api/auth/login`, and Development-only `/api/dev/*` require a JWT Bearer token in the `Authorization` header:

```http
Authorization: Bearer <token>
```

Tokens are issued by `POST /api/auth/login` (default expiry: 60 minutes via `Jwt:ExpiryMinutes`).

## Standard Error Format (`ApiErrorResponse`)

Validation errors (`400`), domain errors (`400`, `403`, `404`, `409`, `429`), authentication failures (`401`), and unhandled errors (`500`) return:

```json
{
  "statusCode": 400,
  "message": "One or more validation errors occurred.",
  "detail": null,
  "errors": {
    "FieldName": ["Validation error message."]
  }
}
```

## Enum Values (Serialized as Strings)

- **`UserRole`:** `Admin`, `Examiner`, `Student`
- **`McqOption`:** `A`, `B`, `C`, `D`
- **`DifficultyLevel`:** `Easy`, `Medium`, `Hard`
- **`AssignmentStatus`:** `Assigned`, `InProgress`, `Submitted`, `Evaluated`
- **`AttemptStatus`:** `InProgress`, `Submitted`, `AutoSubmitted`
- **`ActivityEventType`:** `TabHidden`, `WindowBlur`, `FullscreenExit`, `CopyAttempt`, `PasteAttempt`, `ContextMenu`, `WindowFocus`, `CameraPermissionDenied`, `CameraUnavailable`, `FaceAbsent`, `MultipleFaces`
- **`ActivityReviewStatus`:** `Unreviewed`, `Reviewed`, `Dismissed`, `RequiresFollowUp`

---

## 1. Health & Development

| Method | Route | Auth | Description |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/health` | Public | Returns `{ status, service, environment, timestampUtc }`. |
| `POST` | `/api/dev/seed-users` | Development only (`404` otherwise) | Seeds demo Admin, Examiner, and Student accounts from `DemoUsers:*Password` if missing. |
| `POST` | `/api/dev/reset-student-attempt` | Development only (`404` otherwise) | Body: `{ examinationId?, studentEmail? }`. Clears demo student attempts and resets assignments to `Assigned`. |

---

## 2. Authentication (`/api/auth`)

| Method | Route | Allowed Roles | Description |
| :--- | :--- | :--- | :--- |
| `POST` | `/api/auth/login` | Public | Body: `{ email, password (min 6) }`. Returns `200` `{ token, expiresAtUtc, user: { id, fullName, email, role } }`, `400`, or `401`. |
| `GET` | `/api/auth/me` | Any authenticated | Returns `UserSummaryDto` (`id`, `fullName`, `email`, `role`) from JWT claims. |
| `GET` | `/api/auth/admin-check` | `Admin` | Returns `200` `{ message }` for Admin; `401` if unauthenticated; `403` for Examiner/Student. |

---

## 3. Users / Admin (`/api/users`)

All endpoints in `UsersController` require the `Admin` role.

| Method | Route | Description | Responses |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/users?role=&isActive=` | List users with optional `role` and `isActive` filters. | `200` (`AdminUserDto[]`), `403` |
| `GET` | `/api/users/{id}` | Get user by `Guid`. | `200` (`AdminUserDto`), `404` |
| `POST` | `/api/users` | Create user. Body: `{ fullName, email, password (min 6), role, isActive }`. | `201` (`AdminUserDto`), `400`, `409` |
| `PUT` | `/api/users/{id}` | Update user. Body: `{ fullName, email, role, password? }`. | `200` (`AdminUserDto`), `400`, `404`, `409` |
| `PATCH` | `/api/users/{id}/status` | Activate/deactivate user. Body: `{ isActive }`. | `200` (`AdminUserDto`), `400`, `404` |

`AdminUserDto`: `{ id, fullName, email, role, isActive, createdAtUtc }` (never includes `PasswordHash`).

---

## 4. Subjects (`/api/subjects`)

| Method | Route | Allowed Roles | Description | Responses |
| :--- | :--- | :--- | :--- | :--- |
| `GET` | `/api/subjects` | `Admin`, `Examiner`, `Student` | List all subjects. | `200` (`SubjectResponseDto[]`) |
| `GET` | `/api/subjects/{id}` | `Admin`, `Examiner`, `Student` | Get subject by ID. | `200` (`SubjectResponseDto`), `404` |
| `POST` | `/api/subjects` | `Admin`, `Examiner` | Create subject. Body: `{ name, code, description? }`. | `201`, `400`, `409` (duplicate code) |
| `PUT` | `/api/subjects/{id}` | `Admin`, `Examiner` | Update subject. Body: `{ name, code, description? }`. | `200`, `400`, `404`, `409` |
| `DELETE` | `/api/subjects/{id}` | `Admin`, `Examiner` | Delete subject (blocked with `409` if referenced). | `204`, `404`, `409` |

---

## 5. Questions (`/api/questions`)

Requires `Admin` or `Examiner`. Examiners can only view/edit/delete their own questions (`CreatedByUserId`); Admins can access all.

| Method | Route | Description | Responses |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/questions?subjectId=` | List MCQ questions (optionally filtered by `subjectId`). | `200` (`QuestionResponseDto[]`) |
| `GET` | `/api/questions/{id}` | Get MCQ question by ID. | `200`, `403`, `404` |
| `POST` | `/api/questions` | Create 4-option MCQ. Body: `{ subjectId, prompt, optionA, optionB, optionC, optionD, correctOption, marks (1..100), difficulty }`. | `201`, `400`, `404` |
| `PUT` | `/api/questions/{id}` | Update MCQ question (same body as `POST`). | `200`, `400`, `403`, `404` |
| `DELETE` | `/api/questions/{id}` | Delete MCQ question (blocked with `409` if used in an exam). | `204`, `403`, `404`, `409` |

---

## 6. Examinations & Assignments (`/api/examinations`)

| Method | Route | Allowed Roles | Ownership | Description |
| :--- | :--- | :--- | :--- | :--- |
| `GET` | `/api/examinations` | `Admin`, `Examiner` | Examiner sees own | List `ExaminationSummaryDto[]`. |
| `GET` | `/api/examinations/{id}` | `Admin`, `Examiner` | Creator or Admin | Get `ExaminationDetailDto` (includes questions & assigned students). |
| `POST` | `/api/examinations` | `Admin`, `Examiner` | Creator owns | Create exam. Body: `{ title, description?, subjectId, questionIds[], totalMarks?, passingMarks, startsAtUtc?, endsAtUtc?, durationMinutes? (1..600), isPublished, requireCameraMonitoring, assignedStudentIds[] }`. |
| `PUT` | `/api/examinations/{id}` | `Admin`, `Examiner` | Creator or Admin | Update exam details and questions (same fields except `assignedStudentIds`). |
| `PATCH` | `/api/examinations/{id}/publish` | `Admin`, `Examiner` | Creator or Admin | Publish/unpublish. Body: `{ isPublished }`. |
| `DELETE` | `/api/examinations/{id}` | `Admin`, `Examiner` | Creator or Admin | Delete examination (`204`). |
| `POST` | `/api/examinations/{id}/assignments` | `Admin`, `Examiner` | Creator or Admin | Assign students. Body: `{ studentIds[] }` (min 1). |
| `DELETE` | `/api/examinations/{id}/assignments/{studentId}` | `Admin`, `Examiner` | Creator or Admin | Remove student assignment (`204`). |
| `GET` | `/api/examinations/students` | `Admin`, `Examiner` | Any | List active `Student` accounts (`UserSummaryDto[]`) for assignment UI. |
| `GET` | `/api/examinations/assigned` | `Student` | Assigned student | List published examinations assigned to the student. |
| `GET` | `/api/examinations/{id}/paper` | `Student` | Assigned student | Get `StudentExamPaperDto` (**never exposes `correctOption`**). |

---

## 7. Attempts & Answers (`AttemptsController`)

All endpoints require the `Student` role and attempt ownership.

| Method | Route | Description | Responses |
| :--- | :--- | :--- | :--- |
| `POST` | `/api/examinations/{examinationId}/attempts/start` | Start an attempt for a published, assigned exam within `[StartsAtUtc, EndsAtUtc)`. | `201` (`ExamAttemptDto`), `400` (unpublished/outside window), `403` (not assigned), `409` (duplicate attempt) |
| `GET` | `/api/examinations/{examinationId}/attempt` | Get student's attempt for an exam (auto-finalizes if deadline passed). | `200` (`ExamAttemptDto`), `404` |
| `GET` | `/api/attempts/{attemptId}` | Get attempt details and saved answers (never exposes `correctOption`). | `200` (`ExamAttemptDto`), `403`, `404` |
| `PUT` | `/api/attempts/{attemptId}/answers` | Save/update answer for an `InProgress` attempt. Body: `{ questionId, selectedOption }`. | `200` (`SavedAnswerDto`), `400`, `403`, `404` |
| `GET` | `/api/attempts/{attemptId}/answers` | Get saved answers (`SavedAnswerDto[]`). | `200`, `403`, `404` |
| `POST` | `/api/attempts/{attemptId}/submit` | Submit and evaluate attempt (idempotent if already submitted). | `200` (`AttemptResultDto`), `403`, `404` |
| `GET` | `/api/attempts/{attemptId}/result` | Get finalized result (`AttemptResultDto`). | `200`, `400` (if still `InProgress`), `403`, `404` |

---

## 8. Results (`ResultsController`)

| Method | Route | Allowed Roles | Description |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/results/my` | `Student` | Returns `AttemptResultDto[]` for all finalized attempts of the logged-in student. |
| `GET` | `/api/examinations/{examinationId}/results` | `Admin`, `Examiner` | Returns `ExamResultSummaryDto[]` for the exam (Examiner restricted to own exams; finalizes expired attempts first). |

---

## 9. Monitoring (`MonitoringController`)

| Method | Route | Allowed Roles | Description |
| :--- | :--- | :--- | :--- |
| `POST` | `/api/attempts/{attemptId}/activity` | `Student` | Log single event (`4096` byte limit). Body: `{ eventType, clientEventId?, durationSeconds? (0..86400), details? (max 250) }`. Returns `ActivityLogResponseDto` (includes `suppressed: true` if within 3s cooldown). `429` if >200 events for the attempt. |
| `POST` | `/api/attempts/{attemptId}/activity/batch` | `Student` | Log 1–25 queued events (`16384` byte limit). Body: `{ events: LogActivityEventRequestDto[] }`. Returns `ActivityLogResponseDto[]`. |
| `GET` | `/api/examinations/{examinationId}/activity` | `Admin`, `Examiner` | Paginated, filtered logs (`PagedActivityLogsDto`). Query params: `studentId`, `eventType`, `reviewStatus`, `fromUtc`, `toUtc`, `page` (default 1), `pageSize` (default 50, max 100). |
| `GET` | `/api/examinations/{examinationId}/activity/summary` | `Admin`, `Examiner` | Returns `ExamActivitySummaryDto` with per-student event counts and deterministic `reviewPriorityScore`, `reviewPriorityLabel`, and `reviewPriorityReasons`. |
| `PATCH` | `/api/examinations/{examinationId}/activity/{logId}/review` | `Admin`, `Examiner` | Update log review status and append immutable `ExamActivityReviewAudit`. Body: `{ newStatus, notes? (max 500) }`. |
| `GET` | `/api/examinations/{examinationId}/activity/export` | `Admin`, `Examiner` | Downloads a UTF-8 `text/csv` report of examination monitoring logs. |
