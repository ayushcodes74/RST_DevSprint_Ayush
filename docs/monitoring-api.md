# ExamSphere Browser & Camera Activity Monitoring

## Overview

ExamSphere logs browser activity events — and optional local webcam face-presence signals when `requireCameraMonitoring` is enabled — during an active (`InProgress`) student examination attempt for post-exam review by authorized Examiners and Admins.

> **Limitation:** Monitoring only observes browser-level events (`visibilitychange`, `blur`, `focus`, `fullscreenchange`, `copy`, `paste`, `contextmenu`) and optional client-side MediaPipe webcam signals (`CameraPermissionDenied`, `CameraUnavailable`, `FaceAbsent`, `MultipleFaces`). It does **not** prevent secondary devices or OS-level shortcuts, and monitoring failures never block answer autosaving or exam submission.

## API Endpoints

| Method | Route | Allowed Roles | Description |
| :--- | :--- | :--- | :--- |
| `POST` | `/api/attempts/{attemptId}/activity` | `Student` | Logs a single activity event (`4096` byte limit). Enforces server UTC timestamp, 3s duplicate cooldown per event type, idempotent `clientEventId` deduplication, and max 200 events per attempt (`429` when exceeded). |
| `POST` | `/api/attempts/{attemptId}/activity/batch` | `Student` | Logs 1–25 queued activity events after temporary network loss (`16384` byte limit). |
| `GET` | `/api/examinations/{examinationId}/activity` | `Admin`, `Examiner` | Lists paginated, filtered activity logs (`PagedActivityLogsDto`). Supports `studentId`, `eventType`, `reviewStatus`, `fromUtc`, `toUtc`, `page` (default `1`), and `pageSize` (default `50`, max `100`). Examiner restricted to own exams. |
| `GET` | `/api/examinations/{examinationId}/activity/summary` | `Admin`, `Examiner` | Returns total event count, per-student event breakdowns, and deterministic `reviewPriorityScore`, `reviewPriorityLabel`, and `reviewPriorityReasons`. Examiner restricted to own exams. |
| `PATCH` | `/api/examinations/{examinationId}/activity/{logId}/review` | `Admin`, `Examiner` | Updates an activity log's `reviewStatus` (`{ newStatus, notes? }`) and appends an immutable `ExamActivityReviewAudit` record. |
| `GET` | `/api/examinations/{examinationId}/activity/export` | `Admin`, `Examiner` | Exports the examination's monitoring report as a UTF-8 `text/csv` file. |

### Supported `eventType` Values (`ActivityEventType`)

- `TabHidden` (weight `3`)
- `WindowBlur` (weight `2`)
- `FullscreenExit` (weight `3`)
- `CopyAttempt` (weight `3`)
- `PasteAttempt` (weight `4`)
- `ContextMenu` (weight `1`)
- `WindowFocus` (weight `0`)
- `CameraPermissionDenied` (weight `4`)
- `CameraUnavailable` (weight `2`)
- `FaceAbsent` (weight `4`, plus up to `+4` duration bonus per event)
- `MultipleFaces` (weight `6`)

### Supported `reviewStatus` Values (`ActivityReviewStatus`)

- `Unreviewed`
- `Reviewed`
- `Dismissed` (excluded from `ReviewPriorityCalculator` scoring)
- `RequiresFollowUp`

### Deterministic Review Priority (`ReviewPriorityCalculator`)

- `0–7`: `Low review priority` (single isolated signal is always capped here)
- `8–17`: `Needs review`
- `18+`: `High review priority`
- `+4` bonus when 3 or more distinct non-zero signal types are observed.
- Priority labels assist human review only — they never issue an automated cheating verdict or mark penalty.

## Database Migration

Apply all migrations (including `AddExamActivityLogs` and `AddMonitoringReviewAndCameraFields`) to PostgreSQL:

```powershell
cd backend
dotnet ef database update
```

## Local Testing Steps

1. Start the backend (`cd backend; dotnet run`) and frontend (`cd frontend; npm run dev`).
2. Sign in as a Student at `http://localhost:5173` and start an assigned exam.
3. Trigger events during the active attempt: switch tabs (`TabHidden`), click outside the window (`WindowBlur`), exit fullscreen (`FullscreenExit`), press Ctrl+C (`CopyAttempt`), Ctrl+V (`PasteAttempt`), or right-click (`ContextMenu`).
4. Confirm non-blocking warning notices appear and autosave/submission still succeed.
5. In Swagger (`http://localhost:5093/swagger`) or Postman, authorize as the exam's Examiner (or Admin) and test `GET /api/examinations/{examinationId}/activity`, `GET .../activity/summary`, `PATCH .../activity/{logId}/review`, and `GET .../activity/export`.
