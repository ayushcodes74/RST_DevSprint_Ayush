# ExamSphere Browser Activity Monitoring

## Overview

ExamSphere logs browser activity events during an active (`InProgress`) student examination attempt for post-exam review by authorized Examiners and Admins.

> **Limitation:** Browser activity monitoring only observes browser-level events (`visibilitychange`, `blur`, `fullscreenchange`, `copy`, `paste`, `contextmenu`) and logs them for review. It does **not** prevent all forms of cheating (e.g., secondary devices, OS-level shortcuts, or network-disabled clients). Monitoring failures never block answer autosaving or exam submission.

## API Endpoints

| Method | Route | Allowed Roles | Description |
| :--- | :--- | :--- | :--- |
| `POST` | `/api/attempts/{attemptId}/activity` | `Student` | Logs an activity event for the student's active `InProgress` attempt (server UTC timestamp, 3s duplicate cooldown per event type, max 200 events per attempt) |
| `GET` | `/api/examinations/{examinationId}/activity` | `Admin`, `Examiner` | Lists chronological activity logs for an examination (Examiner restricted to own exams) |
| `GET` | `/api/examinations/{examinationId}/activity/summary` | `Admin`, `Examiner` | Returns total event count and per-student event breakdowns (Examiner restricted to own exams) |

### Supported `eventType` Values
- `TabHidden`
- `WindowBlur`
- `FullscreenExit`
- `CopyAttempt`
- `PasteAttempt`
- `ContextMenu`

## Database Migration

Apply the `AddExamActivityLogs` migration to PostgreSQL without resetting existing data:

```powershell
cd backend
dotnet ef database update
```

## Local Testing Steps

1. Start the backend (`cd backend; dotnet run`) and frontend (`cd frontend; npm run dev`).
2. Sign in as a Student at `http://localhost:5173` and start an assigned exam.
3. Trigger events during the active attempt: switch tabs (`TabHidden`), click outside the window (`WindowBlur`), enter and exit fullscreen (`FullscreenExit`), press Ctrl+C (`CopyAttempt`), Ctrl+V (`PasteAttempt`), or right-click (`ContextMenu`).
4. Confirm non-blocking warning notices appear and autosave/submission still succeed.
5. In Swagger (`http://localhost:5093/swagger`), authorize as the exam's Examiner (or Admin) and call `GET /api/examinations/{examinationId}/activity` and `GET /api/examinations/{examinationId}/activity/summary`.
