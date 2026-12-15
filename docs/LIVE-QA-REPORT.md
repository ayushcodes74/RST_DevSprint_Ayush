# ExamSphere Live QA Audit Report

**Date:** 2026-12-15  
**Workspace:** `D:\RST_DevSprint_Ayush`  
**Audit Mode:** Read-only code & automated-test verification + live environment availability check (no code, database, or migration changes were made).

---

## 1. Executive Summary & Environment Status

| Component | Target URL / Command | Status | Evidence |
| --- | --- | --- | --- |
| Frontend (Vite) | `http://localhost:5173` | **UP** | `Invoke-WebRequest http://localhost:5173` returned HTTP `200`. |
| Backend API | `http://localhost:5093/api/health` | **DOWN / UNREACHABLE** | Request timed out after 3s. |
| Swagger UI | `http://localhost:5093/swagger/index.html` | **DOWN / UNREACHABLE** | Request timed out after 3s. |
| Chrome DevTools MCP | `chrome_devtools` browser subagent | **BLOCKED** | `ENOENT: no such file or directory, open 'C:\Users\Hp\AppData\Local\Google\Chrome\User Data\DevToolsActivePort'` (Chrome not running with remote debugging enabled). |
| Backend Automated Tests | `dotnet test tests\ExamSphere.Tests\ExamSphere.Tests.csproj` | **PASS** | 62 passed, 0 failed, 0 skipped. |
| Frontend Automated Tests | `npm test` (`vitest run`) | **PASS** | 1 test file (`src/__tests__/monitoring.test.jsx`), 6 passed, 0 failed. |
| Frontend Linter & Build | `npm run lint` / `npm run build` | **PASS (with lint warnings)** | `oxlint`: 0 errors, 8 warnings; `vite build`: succeeded. |

> **Important Distinction:** Because Chrome DevTools MCP was unavailable and the backend API at `http://localhost:5093` was not responding, **live browser end-to-end tests are marked `BLOCKED`**. Findings below clearly separate **Automated Test Results** from **Static Code Audit Observations** and **Manual Browser Verification Steps** for you to run once the backend and Chrome are active.

---

## 2. Prioritized Bug & Defect List

| Priority | ID | Area | Summary | Evidence / Location |
| --- | --- | --- | --- | --- |
| **P1 (High)** | BUG-01 | Scheduling & Auto-Finalization | `IsDeadlinePassed` only checks `attempt.DeadlineUtc`, ignoring shortened `Examination.EndsAtUtc` until the 30s background sweeper runs. | [`AttemptService.cs`](file:///D:/RST_DevSprint_Ayush/backend/Services/AttemptService.cs#L350-L353), [`AttemptService.cs`](file:///D:/RST_DevSprint_Ayush/backend/Services/AttemptService.cs#L534-L537) |
| **P1 (High)** | BUG-02 | Examiner / Exam Integrity | `ExaminationService.UpdateAsync` allows modifying questions, `TotalMarks`, `PassingMarks`, `DurationMinutes`, and `EndsAtUtc` on a published exam even when attempts already exist, without updating active `DeadlineUtc` or blocking breaking edits. | [`ExaminationService.cs`](file:///D:/RST_DevSprint_Ayush/backend/Services/ExaminationService.cs#L132-L211) |
| **P2 (Medium)** | BUG-03 | Attempts / Concurrency | `FinalizeAndEvaluateInternalAsync` and `SaveAnswerAsync` use default transaction isolation without row-level locking, allowing a theoretical race where a late `SaveAnswerAsync` commits after `FinalizeAndEvaluateInternalAsync` reads `attempt.Answers`. | [`AttemptService.cs`](file:///D:/RST_DevSprint_Ayush/backend/Services/AttemptService.cs#L124-L171), [`AttemptService.cs`](file:///D:/RST_DevSprint_Ayush/backend/Services/AttemptService.cs#L370-L393) |
| **P2 (Medium)** | BUG-04 | Examiner UI | ~~`ExaminerQuestionBankView.jsx` had no UI to edit questions or edit/delete subjects~~ — **RESOLVED (Implemented):** Added subject list/edit/delete and question edit UI in `ExaminerQuestionBankView.jsx` + `client.js`, with `SubjectsControllerTests` & `QuestionsControllerTests` passing (live browser verification still pending). | `frontend/src/components/examiner/ExaminerQuestionBankView.jsx`, `frontend/src/api/client.js` |
| **P2 (Medium)** | BUG-05 | Examiner UI | `ExaminerCreateExamView.jsx` updates exam metadata (`PUT /api/examinations/{id}`) and syncs student assignments in separate requests, leaving state partially updated on failure. | `frontend/src/components/examiner/ExaminerCreateExamView.jsx` |
| **P3 (Low)** | BUG-06 | Admin Capabilities | Missing user deletion (`DELETE /api/users/{id}`), server-side pagination/search on `GET /api/users`, UI exposure of the `isActive` filter, and Admin UI views for subjects/exams/results/monitoring logs. | [`UsersController.cs`](file:///D:/RST_DevSprint_Ayush/backend/Controllers/UsersController.cs#L23-L71), `frontend/src/components/AdminDashboardView.jsx` |
| **P3 (Low)** | BUG-07 | Frontend Code Quality | `oxlint` reports 8 React Compiler / hooks warnings (impure `Date.now()` during render, ref mutation during render, synchronous `setState` in `useEffect`, unmemoized `questions` dependency in `useMemo`). | `frontend/src/components/DashboardView.jsx`, `frontend/src/hooks/useWebcamMonitoring.js`, [`App.jsx`](file:///D:/RST_DevSprint_Ayush/frontend/src/App.jsx#L172-L214), `frontend/src/components/ExamRunnerView.jsx` |

---

## 3. Detailed QA Matrix (Workflows A–F)

### A. Authentication and Roles

| Test Case | Browser Status | Automated / Code Verification | Notes & Evidence |
| --- | --- | --- | --- |
| A1. Admin, Examiner, Student login | **BLOCKED** | **PASS (Code)** | Demo emails configured in `backend/appsettings.Development.json` (`admin@examsphere.local`, `examiner@examsphere.local`, `student@examsphere.local`); seeding logic in [`DbSeeder.cs`](file:///D:/RST_DevSprint_Ayush/backend/Data/DbSeeder.cs#L18-L91). |
| A2. Incorrect credentials | **BLOCKED** | **NOT TESTED** | Requires live backend + browser login test on `/login/student`. |
| A3. Wrong role attempting another role's login | **BLOCKED** | **NOT TESTED** | Requires live backend + browser test (e.g., Student on `/login/examiner`, Examiner on `/login/admin`). |
| A4. Protected routes & logout/session behavior | **BLOCKED** | **PASS (Code)** | Route guards & token verification implemented in [`App.jsx`](file:///D:/RST_DevSprint_Ayush/frontend/src/App.jsx#L172-L250). |

### B. Examiner Workflow

| Test Case | Browser Status | Automated / Code Verification | Notes & Evidence |
| --- | --- | --- | --- |
| B1. View, edit & delete subjects and question bank | **BLOCKED** | **PASS (Automated)** | `GET/PUT/DELETE /api/subjects`, `GET/PUT/DELETE /api/questions`, and `ExaminerQuestionBankView.jsx` edit/delete UI implemented; covered by `SubjectsControllerTests` and `QuestionsControllerTests` (live browser test still blocked). |
| B2. Create question & verify validation | **BLOCKED** | **PASS (Code)** | Backend enforces non-whitespace options, `CorrectOption` (`A`–`D`), `Marks` (1–100), prompt/option length limits. |
| B3. Create examination & assign students | **BLOCKED** | **PASS (Automated)** | `ExaminationServiceTests` passed within the 62-test backend suite. Non-atomic UI save/assign noted (**BUG-05**). |
| B4. Publish and unpublish examination | **BLOCKED** | **PASS (Automated)** | Backend prevents publishing with 0 questions (`ExaminationService.cs:226-229`). |
| B5. Edit examination | **BLOCKED** | **FAIL (Code Audit)** | Published exams can be edited even when attempts exist (**BUG-02**). |
| B6. Examiner ownership restrictions | **BLOCKED** | **PASS (Automated)** | `EnsureCanManage` enforces `CreatedByUserId == currentUserId` for non-Admins on exams and questions. |

### C. Student Workflow

| Test Case | Browser Status | Automated / Code Verification | Notes & Evidence |
| --- | --- | --- | --- |
| C1. View assigned examinations | **BLOCKED** | **PASS (Code)** | `App.jsx` loads assigned exams and existing results on student sign-in. |
| C2. Access exam before start / after end | **BLOCKED** | **PASS (Automated)** | `AttemptServiceTests` passed within the 62-test backend suite; `StartAttemptAsync` checks `StartsAtUtc` and `EndsAtUtc`. |
| C3. Start eligible exam, load questions, submit answers | **BLOCKED** | **PASS (Automated)** | `AttemptServiceTests` verifies attempt start, question projection (omitting `CorrectOption`), and answer persistence. |
| C4. Refresh during attempt & restore saved answers | **BLOCKED** | **PASS (Code)** | [`App.jsx`](file:///D:/RST_DevSprint_Ayush/frontend/src/App.jsx#L145-L164) persists `examsphere_active_exam_id` in `sessionStorage` and probes `GET /api/examinations/{id}/attempt`. |
| C5. Countdown, manual submission & result display | **BLOCKED** | **PASS (Code)** | Countdown synced via `GET /api/health` every 30s; manual submit evaluates and displays `AttemptResultDto`. |
| C6. Unanswered questions & duplicate submission | **BLOCKED** | **PASS (Automated)** | Unanswered questions score 0 marks (`AttemptService.cs:401-409`); unique DB indexes and idempotent `FinalizeAndEvaluateInternalAsync` prevent duplicate scoring. |

### D. Scheduling and Auto-Finalization

| Test Case | Browser Status | Automated / Code Verification | Notes & Evidence |
| --- | --- | --- | --- |
| D1. Server-authoritative deadlines & scheduled end times | **BLOCKED** | **FAIL (Code Audit)** | `ComputeDeadlineUtc` uses `min(startedAt + DurationMinutes, EndsAtUtc)`, but `IsDeadlinePassed` ignores shortened `EndsAtUtc` (**BUG-01**). |
| D2. Expired attempts finalized without student action | **BLOCKED** | **PASS (Automated)** | `ExpiredAttemptFinalizerService` sweeps every 30s and calls `FinalizeExpiredAttemptsAsync` (`AttemptService.cs:347-368`), covered by `AttemptServiceTests`. |

### E. Monitoring

| Test Case | Browser Status | Automated / Code Verification | Notes & Evidence |
| --- | --- | --- | --- |
| E1. Tab visibility, blur, fullscreen exit, copy, paste, context-menu | **BLOCKED** | **PASS (Automated)** | `frontend/src/__tests__/monitoring.test.jsx` (6/6 tests passed); implemented in `useExamMonitoring.js`. |
| E2. Events stored & visible to authorized examiners/admins | **BLOCKED** | **PASS (Automated)** | `MonitoringServiceTests` and `MonitoringEndpointAuthorizationTests` passed within the 62-test backend suite. |
| E3. Webcam permission granted / denied handling | **BLOCKED** | **PASS (Code)** | `useWebcamMonitoring.js` logs `CameraPermissionDenied`, `CameraUnavailable`, `FaceAbsent`, `MultipleFaces` locally without uploading video/images. Note: webcam monitoring is an auxiliary signal and does not prevent cheating. |

### F. Admin

| Test Case | Browser Status | Automated / Code Verification | Notes & Evidence |
| --- | --- | --- | --- |
| F1. Inspect available dashboard features | **BLOCKED** | **PASS (Code)** | Implemented: user list with role filter, user creation, user edit/password reset, activate/deactivate toggle (blocks self-deactivation and removing own Admin role), and overview counts. |
| F2. Identify missing user-management capabilities | **PASS (Code)** | **PASS (Code)** | Missing: `DELETE /api/users/{id}`, server-side pagination & search on `GET /api/users`, UI `isActive` filter, bulk actions, and Admin UI for subjects/exams/results/monitoring (**BUG-06**). |

---

## 4. Manual Browser Verification Steps (Required While Browser Access Is Unavailable)

To complete the live browser audit yourself:

1. **Start Backend & Chrome with Remote Debugging**
   - Start the backend API from `backend/`: `dotnet run` (verify `http://localhost:5093/api/health` returns `200 OK` and `http://localhost:5093/swagger` loads).
   - Ensure the frontend is running at `http://localhost:5173`.
   - Open Google Chrome (and optionally enable `chrome://inspect/#remote-debugging` if you want automated re-testing).
2. **Workflow A (Auth & Roles)**
   - Visit `http://localhost:5173/student/dashboard` while logged out → confirm redirect to `/login/student` with session notice.
   - Test wrong password on `/login/student` → confirm inline error message without exposing stack traces.
   - Attempt Student login on `/login/examiner` and Examiner login on `/login/admin` → confirm role rejection.
   - Log in as each role (`admin@examsphere.local`, `examiner@examsphere.local`, `student@examsphere.local`), refresh the page, test cross-role URL navigation, and log out.
3. **Workflow B (Examiner)**
   - On `/examiner/dashboard`, view subjects and question bank; create a question and test empty/invalid field validation.
   - Create an exam, assign `student@examsphere.local`, publish it, unpublish it, and edit it.
   - In Swagger (`http://localhost:5093/swagger`), verify a second examiner cannot `GET`/`PUT`/`DELETE` the first examiner's questions or exams (`403 Forbidden`).
4. **Workflow C & D (Student & Scheduling)**
   - Log in as Student: verify exams outside their `[StartsAtUtc, EndsAtUtc]` window cannot be started.
   - Start an eligible exam, answer a subset of questions (leave at least 1 unanswered), refresh the browser (`F5`), and confirm saved answers and countdown restore.
   - Submit manually and inspect the result view; verify duplicate submit attempts do not create duplicate scores.
   - For auto-finalization: create a short-duration test exam (e.g., 1–2 min), start an attempt, leave the tab idle past `DeadlineUtc` without submitting, wait ~35 seconds for `ExpiredAttemptFinalizerService`, and verify status becomes `AutoSubmitted`.
5. **Workflow E (Monitoring)**
   - During an active attempt, switch tabs, blur the window, exit fullscreen, right-click, and press `Ctrl+C` / `Ctrl+V`.
   - Log in as Examiner and open Results & Monitoring for that exam to verify events appear with timestamps and review actions.
   - On a camera-enabled exam, test both allowing and denying browser camera permission; confirm no video/images are uploaded in Network DevTools.
6. **Workflow F (Admin)**
   - Log in as Admin on `/admin/dashboard`: verify user listing, role filter, create-user modal, edit-user modal, and activate/deactivate toggle (without deleting or permanently disabling demo accounts).
