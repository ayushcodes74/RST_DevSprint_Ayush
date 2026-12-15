# ExamSphere — RST DevSprint Requirements Traceability Audit

**Audit Date:** 2026-12-15  
**Source of Truth:** RST DevSprint - ExamSphere Problem Statement PDF (15 pages)  
**Allowed Statuses:** `IMPLEMENTED`, `PARTIALLY IMPLEMENTED`, `MISSING`, `NOT VERIFIED`

> **Provisional Audit Note:** The official RST DevSprint Problem Statement PDF is not present in this repository. Requirements below are traced from the prior 15-page PDF summary and labeled provisional until cross-checked against the official PDF.
>
> **Verification Note:** Automated backend tests (`dotnet test`: 62 passed, 0 failed, 0 skipped on SQLite in-memory + `WebApplicationFactory`) and frontend checks (`npm test`: 6 passed with mocked camera/detector; `npm run lint`: 0 errors, 8 warnings; `npm run build`: succeeded) were executed and verified. Live browser + PostgreSQL end-to-end verification for the full workflow remains **NOT VERIFIED**.

---

## 1. Feature-Wise Requirements

### Feature 1: Authentication and User Management (PDF p.3)

| Requirement (PDF) | Mandatory / Optional | Backend Status & File | Frontend Status & File | Automated Test Coverage | Live Browser / DB Verification | Missing Work & Priority |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| Provide login using email and password | Mandatory | **IMPLEMENTED** — `backend/Controllers/AuthController.cs`, `backend/Services/AuthService.cs` (`POST /api/auth/login`) | **IMPLEMENTED** — `frontend/src/components/RoleLoginView.jsx`, `frontend/src/api/client.js` | **IMPLEMENTED** — `MonitoringEndpointAuthorizationTests.cs` (logs in all 3 roles via `/api/auth/login`) | **NOT VERIFIED** | Verify live browser login against PostgreSQL (**High**) |
| Use JWT-based authentication for protected APIs | Mandatory | **IMPLEMENTED** — `backend/Program.cs`, `backend/Services/AuthService.cs` | **IMPLEMENTED** — `frontend/src/api/client.js` (`Authorization: Bearer`) | **IMPLEMENTED** — `MonitoringEndpointAuthorizationTests.cs` (401 anonymous vs 200/403 authenticated) | **NOT VERIFIED** | None (**High**) |
| Support Administrator, Examiner and Student roles | Mandatory | **IMPLEMENTED** — `backend/Models/Enums.cs` (`UserRole`: `Admin`, `Examiner`, `Student`) | **IMPLEMENTED** — `/login/student`, `/login/examiner`, `/login/admin` in `frontend/src/App.jsx` | **IMPLEMENTED** — `MonitoringEndpointAuthorizationTests.cs` | **NOT VERIFIED** | None (**High**) |
| Allow Administrator to create, update and deactivate user accounts | Mandatory | **IMPLEMENTED** — `backend/Controllers/UsersController.cs`, `backend/Services/UserService.cs`, `backend/DTOs/Users/UserDtos.cs` (`GET`, `POST`, `PUT`, `PATCH /status`) | **IMPLEMENTED** — User management UI in `frontend/src/components/AdminDashboardView.jsx` | **IMPLEMENTED** — `UsersControllerTests.cs` (CRUD, role/status, self-protection) | **NOT VERIFIED** | Verify live browser + PostgreSQL admin user management; `DELETE /api/users/{id}` is not implemented (**Medium**) |
| Store passwords securely using appropriate password-hashing mechanism | Mandatory | **IMPLEMENTED** — `IPasswordHasher<User>` (`PasswordHasher<User>`) in `AuthService.cs` & `DbSeeder.cs` | N/A | **IMPLEMENTED** — Verified via login in `MonitoringEndpointAuthorizationTests.cs` | **NOT VERIFIED** | None (**High**) |
| Restrict APIs and data according to authenticated user's role | Mandatory | **IMPLEMENTED** — `[Authorize(Roles = ...)]` + ownership checks in `AttemptService.cs`, `ExaminationService.cs`, `QuestionService.cs`, `MonitoringService.cs` | **IMPLEMENTED** — Role-guarded routes in `App.jsx` & `/api/auth/me` verification in `RoleLoginView.jsx` | **IMPLEMENTED** — `MonitoringEndpointAuthorizationTests.cs`, `AttemptServiceTests.cs`, `ExaminationServiceTests.cs` | **NOT VERIFIED** | None (**High**) |

---

### Feature 2: Subject and Question Bank Management (PDF p.4)

| Requirement (PDF) | Mandatory / Optional | Backend Status & File | Frontend Status & File | Automated Test Coverage | Live Browser / DB Verification | Missing Work & Priority |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| Create and manage subjects (authorized users only) | Mandatory | **IMPLEMENTED** — `backend/Controllers/SubjectsController.cs`, `backend/Services/SubjectService.cs` | **IMPLEMENTED** — `ExaminerQuestionBankView.jsx` supports Create, List, Edit & Delete; `client.js` | **IMPLEMENTED** — `SubjectsControllerTests.cs` (CRUD, 401/403, duplicate code 409, FK delete conflict 409) | **NOT VERIFIED** | Verify in live browser + PostgreSQL (**Medium**) |
| Full CRUD operations for questions | Mandatory | **IMPLEMENTED** — `backend/Controllers/QuestionsController.cs`, `backend/Services/QuestionService.cs` | **IMPLEMENTED** — `ExaminerQuestionBankView.jsx` supports Create, List, Filter, Edit & Delete | **IMPLEMENTED** — `QuestionsControllerTests.cs` (CRUD, validation, 401/403, cross-examiner 403, FK delete conflict 409) | **NOT VERIFIED** | Verify in live browser + PostgreSQL (**Medium**) |
| Support MCQ with 4 options and 1 correct answer | Mandatory | **IMPLEMENTED** — `backend/Models/Question.cs` (`OptionA`–`OptionD`, `CorrectOption`) | **IMPLEMENTED** — `ExaminerQuestionBankView.jsx` | **IMPLEMENTED** — Exercised in `AttemptServiceTests.cs` & `ExaminationServiceTests.cs` | **NOT VERIFIED** | None (**High**) |
| Assign marks and difficulty level to each question (`Easy`, `Medium`, `Hard`) | Mandatory | **IMPLEMENTED** — `Question.cs`, `Enums.cs` (`DifficultyLevel`) | **IMPLEMENTED** — `ExaminerQuestionBankView.jsx` | **IMPLEMENTED** — `ExaminationServiceTests.cs` | **NOT VERIFIED** | None (**High**) |
| Associate questions with subjects | Mandatory | **IMPLEMENTED** — `Question.SubjectId` FK + validation in `QuestionService.cs` | **IMPLEMENTED** — Subject selector & filter in `ExaminerQuestionBankView.jsx` | **IMPLEMENTED** — `ExaminationServiceTests.cs` | **NOT VERIFIED** | None (**High**) |
| Keep correct answers server-side; never expose through student-facing APIs | Mandatory | **IMPLEMENTED** — `StudentQuestionDto`, `ExamAttemptDto`, `StudentExamPaperDto` omit `CorrectOption` | **IMPLEMENTED** — `ExamRunnerView.jsx` | **IMPLEMENTED** — `AttemptServiceTests.StudentDtos_NeverExposeCorrectOption_AndOwnershipIsEnforced` | **NOT VERIFIED** | None (**Critical**) |

---

### Feature 3: Examination Creation and Scheduling (PDF p.4)

| Requirement (PDF) | Mandatory / Optional | Backend Status & File | Frontend Status & File | Automated Test Coverage | Live Browser / DB Verification | Missing Work & Priority |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| Configure Title, Description, Subject, Selected Questions, Total/Passing Marks, Start/End, Optional Duration, Assigned Students/Groups, Published Status | Mandatory (Duration optional per PDF) | **IMPLEMENTED** (except Student Groups) — `Examination.cs`, `ExaminationsController.cs`, `ExaminationService.cs` | **IMPLEMENTED** — `ExaminerCreateExamView.jsx`, `ExaminerExamsView.jsx` | **IMPLEMENTED** — `ExaminationServiceTests.cs` | **NOT VERIFIED** | Student Groups not implemented (individual student assignment is implemented) (**Optional / Low**) |
| Rules 1–3: Not available before start; eligible students can start at scheduled start; cannot start after end | Mandatory | **IMPLEMENTED** — `AttemptService.StartAttemptAsync` | **IMPLEMENTED** — `DashboardView.jsx`, `InstructionsView.jsx` | **IMPLEMENTED** — `AttemptServiceTests.cs` (`StartsAtUtc`, `EndsAtUtc` boundary tests) | **NOT VERIFIED** | Verify in live browser + PostgreSQL (**High**) |
| Rules 4–5: Auto-finalize at scheduled end; duration = earliest of `(duration, scheduled end)` | Mandatory | **IMPLEMENTED** — `AttemptService.ComputeDeadlineUtc`, `ExpiredAttemptFinalizerService.cs` | **IMPLEMENTED** — `ExamRunnerView.jsx` | **IMPLEMENTED** — `AttemptServiceTests.cs` (`ExpiredAttemptFinalizerService_AutoFinalizesOverdueAttempt_WithoutStudentAction`, `EndsAtUtc` precedence) | **NOT VERIFIED** | Verify 30s background sweep against live PostgreSQL (**High**) |
| Rules 6–7: Server time authoritative; store UTC; display local timezone | Mandatory | **IMPLEMENTED** — `DateTime.UtcNow` across `AttemptService.cs` & `MonitoringService.cs` | **IMPLEMENTED** — `GET /api/health` clock reconciliation + `toLocaleString()` in `examUtils.js` | **IMPLEMENTED** — `AttemptServiceTests.cs` | **NOT VERIFIED** | None (**High**) |

---

### Feature 4: Student Examination Interface (PDF p.5)

| Requirement (PDF) | Mandatory / Optional | Backend Status & File | Frontend Status & File | Automated Test Coverage | Live Browser / DB Verification | Missing Work & Priority |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| Display assigned examinations, instructions, schedule, duration | Mandatory | **IMPLEMENTED** — `GET /api/examinations/assigned` | **IMPLEMENTED** — `DashboardView.jsx`, `InstructionsView.jsx` | **IMPLEMENTED** — `ExaminationService.GetAssignedForStudentAsync` | **NOT VERIFIED** | None (**High**) |
| Start within scheduled window; display questions/options; navigate; answered/unanswered status | Mandatory | **IMPLEMENTED** — `AttemptsController.cs` | **IMPLEMENTED** — `ExamRunnerView.jsx` (palette + Prev/Next) | **IMPLEMENTED** — `monitoring.test.jsx` (`ExamRunnerView regression`), `AttemptServiceTests.cs` | **NOT VERIFIED** | None (**High**) |
| Save/update answers before submission or expiry; server-based countdown; manual submit with confirmation; preserve state after refresh/network loss | Mandatory | **IMPLEMENTED** — `AttemptService.SaveAnswerAsync`, `SubmitAttemptAsync`, `GetAttemptAsync` | **IMPLEMENTED** — `ExamRunnerView.jsx`, `sessionStorage` active exam restore in `App.jsx` | **IMPLEMENTED** — `AttemptServiceTests.cs` (reconnection restore, deadline reject), `monitoring.test.jsx` | **NOT VERIFIED** | None (**High**) |

---

### Feature 5: Automatic Evaluation and Results (PDF p.5)

| Requirement (PDF) | Mandatory / Optional | Backend Status & File | Frontend Status & File | Automated Test Coverage | Live Browser / DB Verification | Missing Work & Priority |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| Auto-evaluate MCQ answers; calculate marks, percentage, pass/fail; zero marks for unanswered; prevent duplicate submissions/results | Mandatory | **IMPLEMENTED** — `AttemptService.FinalizeAndEvaluateInternalAsync` (`BeginTransactionAsync` + `EvaluatedAtUtc` guard) | **IMPLEMENTED** — `ResultView.jsx`, `submitting` lock in `ExamRunnerView.jsx` | **IMPLEMENTED** — `AttemptServiceTests.cs` | **NOT VERIFIED** | None (**High**) |
| Students view own results when published; Examiners view managed exam results; Admins view all | Mandatory | **PARTIALLY IMPLEMENTED** — `ResultsController.cs` (`GET /api/results/my`, `GET /api/examinations/{id}/results`) | **IMPLEMENTED** — `ResultView.jsx`, `ExaminerResultsAndMonitoringView.jsx` | **IMPLEMENTED** — `AttemptServiceTests.cs` | **NOT VERIFIED** | Student results are visible immediately upon finalization; no separate `ResultsPublished` toggle independent of `Examination.IsPublished` (**Medium**) |

---

### Feature 6: Browser Activity Monitoring (PDF p.5)

| Requirement (PDF) | Mandatory / Optional | Backend Status & File | Frontend Status & File | Automated Test Coverage | Live Browser / DB Verification | Missing Work & Priority |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| Record tab switching, window focus loss, full-screen exit, copy/paste/context menu with timestamp, student, exam, attempt & warning | Mandatory | **IMPLEMENTED** — `MonitoringController.cs`, `MonitoringService.cs`, `ExamActivityLog.cs` | **IMPLEMENTED** — `useExamMonitoring.js`, `ExamRunnerView.jsx` | **IMPLEMENTED** — `MonitoringServiceTests.cs`, `monitoring.test.jsx` | **NOT VERIFIED** | Apply `AddExamActivityLogs` & `AddMonitoringReviewAndCameraFields` migrations and test in live browser (**High**) |
| Best-effort framing (no claims of complete cheating prevention) | Mandatory | **IMPLEMENTED** — `ReviewPriorityCalculator.cs`, `docs/monitoring-api.md` | **IMPLEMENTED** — `ExaminerResultsAndMonitoringView.jsx` | N/A | N/A | Update `docs/monitoring-api.md` for new camera/review/export endpoints (**Medium**) |

---

### Feature 7: Admin and Examiner Dashboard (PDF p.6)

| Requirement (PDF) | Mandatory / Optional | Backend Status & File | Frontend Status & File | Automated Test Coverage | Live Browser / DB Verification | Missing Work & Priority |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| Total students & examiners count; total exams; upcoming/active/completed exams; exam-wise participation; results & pass/fail summary; student-wise activity logs & event counts | Mandatory | **PARTIALLY IMPLEMENTED** — Examiner stats/results/logs exist; no dedicated Admin system-summary endpoint (`totalStudents`, `totalExaminers`, `upcoming/active/completed`) | **PARTIALLY IMPLEMENTED** — `ExaminerDashboardView.jsx` + `ExaminerResultsAndMonitoringView.jsx` cover Examiner workflows; `AdminDashboardView.jsx` lacks user counts, upcoming/active/completed breakdown, participation, results, and activity logs | **MISSING** (no Dashboard UI tests or Admin summary endpoint tests) | **NOT VERIFIED** | Add Admin/Examiner dashboard summary metrics & wire `AdminDashboardView.jsx` to view results, participation, and activity logs (**Critical**) |

---

## 2. Technical, Testing, Git & Documentation Deliverables (PDF pp. 6–14)

| Deliverable / Rule | Mandatory / Optional | Current Status & Evidence | Missing Work & Priority |
| :--- | :--- | :--- | :--- |
| **Tech Stack** (C#, ASP.NET Core .NET 10, EF Core, PostgreSQL, JWT, React, Swagger) | Mandatory | **IMPLEMENTED** — `backend/ExamSphere.Api.csproj`, `frontend/package.json`, `Program.cs` | None |
| **Backend Architecture** (Controllers, Services, DTOs, DI, async, validation, error middleware, migrations) | Mandatory | **IMPLEMENTED** — `Controllers/`, `Services/`, `DTOs/`, `Models/`, `Data/`, `Middleware/`, `Migrations/`. `dotnet ef migrations list` against `tcp://localhost:5433` (`examsphere_db`) shows 4 migrations applied and `20261215120156_AddMonitoringReviewAndCameraFields` **Pending**. | Apply pending migration (`dotnet ef database update`) and run live E2E verification (**Critical**) |
| **API Testing with Postman** (collection with Auth, User Mgmt, Subjects, Questions, Exams, Attempts, Answers, Results, Monitoring + 5 demo scenarios) | Mandatory | **IMPLEMENTED** — `docs/ExamSphere.postman_collection.json` (Postman v2.1.0, 8 folders, 67 requests, validated JSON) | Execute live Postman collection run against running Development API (**High**) |
| **Git Repository Rules** (`RST_DevSprint_YourName`, min 5 meaningful commits, no bad commit messages) | Mandatory | **IMPLEMENTED** — 12 descriptive commits in `git log`; remote `RST_DevSprint_Ayush.git` | Keep committing incrementally (**High**) |
| **GitHub Public Repo & Collaborator (`ricrbhopal`)** | Mandatory | **NOT VERIFIED** — Cannot verify GitHub visibility or collaborator invite from local workspace | Verify on GitHub that repo is public and `ricrbhopal` is added as collaborator (**Critical**) |
| **`.env.example` Files** (`backend/.env.example`, `frontend/.env.example`) | Mandatory (PDF p.9, 11) | **IMPLEMENTED** — `backend/.env.example` (placeholders only) and `frontend/.env.example` both exist | None |
| **Documentation (`README.md` & `docs/`)** (`API-DOCUMENTATION.md`, `ER-DIAGRAM.md`, `ARCHITECTURE.md`, `HOW-TO-RUN.md`, README screenshots/schema/endpoints/future improvements) | Mandatory (PDF pp. 9–11) | **IMPLEMENTED** — `README.md`, `docs/API-DOCUMENTATION.md`, `docs/ARCHITECTURE.md`, `docs/ER-DIAGRAM.md`, `docs/HOW-TO-RUN.md`, `docs/examiner-api.md`, `docs/attempts-api.md`, `docs/monitoring-api.md` | Optional: add UI screenshots to `README.md` (**Low**) |
| **No real passwords/secrets/connection strings committed** | Mandatory | **IMPLEMENTED** — Secrets use `dotnet user-secrets` / env vars | Keep checking before every push (**Critical**) |

---

## 3. Prioritized Next Steps

### Critical Gaps Blocking Submission / Demo
1. **Live End-to-End Verification:** Start the backend in `Development` mode (`cd backend; dotnet run --launch-profile http`) and execute a full live browser + Postman walkthrough against the local PostgreSQL database.
2. **Admin & Examiner Dashboard Metrics:** Expose student/examiner counts, upcoming/active/completed exam breakdown, exam-wise participation, and Admin access to results & activity logs in `AdminDashboardView.jsx`.
3. **GitHub Repository Checks:** Confirm on GitHub that the repository is **public** and `ricrbhopal` is added as a collaborator.

### Recommended Implementation Order
1. Backend Admin `UsersController` + Admin dashboard summary endpoint + unit/integration tests.
2. Frontend `AdminDashboardView.jsx` (user management + system stats + results/monitoring access) + `ExaminerQuestionBankView.jsx` edit forms.
3. Apply EF Core migrations to local PostgreSQL and run live browser E2E verification.
4. Create `docs/ExamSphere.postman_collection.json`, `backend/.env.example`, `docs/ER-DIAGRAM.md`, `docs/HOW-TO-RUN.md`, `docs/API-DOCUMENTATION.md`, and update `README.md` with screenshots and schema.

### Optional / Beyond-PDF Enhancements Already Built
- Opt-in webcam permission flow (`InstructionsView.jsx`, `useWebcamMonitoring.js`) and local MediaPipe `FaceDetector` (`facePresenceMonitor.js`).
- Activity review workflow with immutable `ExamActivityReviewAudit` trail, deterministic `ReviewPriorityCalculator`, and CSV report export (`GET /api/examinations/{id}/activity/export`).
- Student groups (`Assigned students or student groups` on PDF p.4) — individual student assignment is implemented; group entity is optional.
