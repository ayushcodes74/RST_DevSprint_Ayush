# ExamSphere — Remaining Features & Deliverables Plan

**Date:** 2026-12-15  
**Workspace:** `D:\RST_DevSprint_Ayush`  
**Status:** Planning Only (No source code or database changes made)

> [!IMPORTANT]
> **Official PDF Availability Notice:** The official RST DevSprint Problem Statement PDF was **not found** in `D:\RST_DevSprint_Ayush`. All requirements below are traced from the secondary audit in [REQUIREMENTS-TRACEABILITY.md](file:///D:/RST_DevSprint_Ayush/docs/REQUIREMENTS-TRACEABILITY.md) and verified against the current codebase. Requirements whose exact wording or mandatory scope depends on the primary PDF are labeled **Unconfirmed (PDF unavailable)** and should be confirmed against the official PDF before implementation.

---

## Executive Summary of Current Codebase State

| Priority Area | Current Codebase Status | Action Needed |
| :--- | :--- | :--- |
| 1. Admin User Management | **Already Implemented** (Backend + Frontend + Tests) | Verify edge cases; update stale traceability doc |
| 2. Subject Edit/Delete UI | **Backend Implemented / Frontend Missing** | Add `client.js` methods, UI in `ExaminerQuestionBankView.jsx`, and backend tests |
| 3. Question Edit UI | **Backend + `client.js` Implemented / Frontend UI Missing** | Add inline/form edit UI in `ExaminerQuestionBankView.jsx` and backend tests |
| 4. Results Publication Controls | **Not Implemented (Unconfirmed)** | Confirm against official PDF before adding `ResultsPublished` flag |
| 5. Other Mandatory Gaps | **Admin Dashboard Metrics/Views & Submission Deliverables Missing** | Extend `AdminDashboardView.jsx`, add `backend/.env.example`, Postman collection, and docs |

---

## 1. Admin User Management

**Requirement Source:** Feature 1 in [REQUIREMENTS-TRACEABILITY.md](file:///D:/RST_DevSprint_Ayush/docs/REQUIREMENTS-TRACEABILITY.md) (*Unconfirmed against primary PDF*).

### Current Implementation (Already in Repo)
- **Controller:** [UsersController.cs](file:///D:/RST_DevSprint_Ayush/backend/Controllers/UsersController.cs) (`[Authorize(Roles = nameof(UserRole.Admin))]`)
  - `GET /api/users?role=&isActive=`
  - `GET /api/users/{id:guid}`
  - `POST /api/users`
  - `PUT /api/users/{id:guid}`
  - `PATCH /api/users/{id:guid}/status`
- **Service & DTOs:** [UserService.cs](file:///D:/RST_DevSprint_Ayush/backend/Services/UserService.cs), [UserDtos.cs](file:///D:/RST_DevSprint_Ayush/backend/DTOs/Users/UserDtos.cs)
  - `AdminUserDto` exposes `Id`, `FullName`, `Email`, `Role`, `IsActive`, `CreatedAtUtc` — never `PasswordHash`.
  - Self-protection rules: Admin cannot remove their own `Admin` role or deactivate their own account.
  - Password hashing uses `IPasswordHasher<User>`.
- **Inactive Account Auth Block:** [AuthService.cs](file:///D:/RST_DevSprint_Ayush/backend/Services/AuthService.cs#L40-L43) rejects login when `user is null || !user.IsActive`.
- **Frontend:** [AdminDashboardView.jsx](file:///D:/RST_DevSprint_Ayush/frontend/src/components/AdminDashboardView.jsx) + [client.js](file:///D:/RST_DevSprint_Ayush/frontend/src/api/client.js#L264-L290) support listing, role filtering, creating, inline editing, and deactivating/reactivating users.
- **Tests:** [UsersControllerTests.cs](file:///D:/RST_DevSprint_Ayush/tests/ExamSphere.Tests/UsersControllerTests.cs) tests 401/403 negative auth, CRUD, deactivation/reactivation, and secret omission.

### Minor Gaps / Follow-ups
- **UI Filter:** `AdminDashboardView.jsx` currently filters by `roleFilter` only; optionally add an `isActive` status filter (`All` / `Active` / `Deactivated`) using the existing `api.getUsers(role, isActive)` parameter.
- **Session Revocation Note:** `AuthController.Me()` reads JWT claims without re-checking `User.IsActive` in the database, so an already-issued JWT remains valid until `Jwt:ExpiryMinutes` expires. Confirm if immediate token invalidation on deactivation is needed.
- **Traceability Doc:** Update [REQUIREMENTS-TRACEABILITY.md](file:///D:/RST_DevSprint_Ayush/docs/REQUIREMENTS-TRACEABILITY.md) row 20 from `MISSING` to `IMPLEMENTED`.

---

## 2. Subject Edit/Delete UI

**Requirement Source:** Feature 2 ("Create and manage subjects (authorized users only)") in [REQUIREMENTS-TRACEABILITY.md](file:///D:/RST_DevSprint_Ayush/docs/REQUIREMENTS-TRACEABILITY.md) (*Unconfirmed against primary PDF*).

### Existing Backend & Constraints
- **Controller:** [SubjectsController.cs](file:///D:/RST_DevSprint_Ayush/backend/Controllers/SubjectsController.cs) (`PUT /api/subjects/{id}`, `DELETE /api/subjects/{id}` with `[Authorize(Roles = "Admin,Examiner")]`).
- **Service & FK Integrity:** [SubjectService.cs](file:///D:/RST_DevSprint_Ayush/backend/Services/SubjectService.cs#L81-L96) checks `Questions.AnyAsync(q => q.SubjectId == id) || Examinations.AnyAsync(e => e.SubjectId == id)` and throws `ConflictException` (HTTP 409). [AppDbContext.cs](file:///D:/RST_DevSprint_Ayush/backend/Data/AppDbContext.cs#L46-L62) enforces `DeleteBehavior.Restrict` on both FKs.
- **DTO Validation:** [SubjectDtos.cs](file:///D:/RST_DevSprint_Ayush/backend/DTOs/Subjects/SubjectDtos.cs) (`Name` max 100, `Code` max 30, `Description` max 500; normalized uppercase unique `Code`).

### Planned Changes
- **Affected Files:**
  - [client.js](file:///D:/RST_DevSprint_Ayush/frontend/src/api/client.js)
  - [ExaminerQuestionBankView.jsx](file:///D:/RST_DevSprint_Ayush/frontend/src/components/examiner/ExaminerQuestionBankView.jsx)
  - New test file: `tests/ExamSphere.Tests/SubjectsControllerTests.cs`
- **API Design:** Reuse existing `PUT /api/subjects/{id}` and `DELETE /api/subjects/{id}` (no backend controller/service changes needed).
- **UI Changes:**
  - Add `updateSubject(id, data)` and `deleteSubject(id)` to `api` in `client.js`.
  - Add a collapsible/card **Manage Subjects** table in `ExaminerQuestionBankView.jsx` showing `Name`, `Code`, `Description`, and `Actions` (`Edit`, `Delete`).
  - Inline edit row (or pre-filled form) with `Name`, `Code`, `Description`, `Save`, `Cancel`.
  - Delete button with confirmation prompt (`window.confirm`) and clear display of 409 Conflict errors when a subject is referenced by questions or examinations.
- **Validation Rules:**
  - Client-side: non-empty `Name` (<= 100 chars) and `Code` (<= 30 chars).
  - Server-side (existing): `400 BadRequest` on invalid DTO, `409 Conflict` on duplicate code or in-use delete, `404 NotFound` on missing ID.
- **Tests:**
  - `SubjectsControllerTests.cs`:
    - Negative auth: Anonymous -> `401`, Student -> `403` on `POST`/`PUT`/`DELETE`.
    - Examiner/Admin can create, update, and delete unused subject (`204`).
    - Duplicate `Code` on update -> `409`.
    - Deleting subject referenced by a `Question` or `Examination` -> `409` (preserves data integrity).
- **Migration Needs:** None.
- **Acceptance Criteria:**
  - Examiners/Admins can edit subject name/code/description and delete unused subjects from the UI.
  - Attempting to delete a subject with linked questions or exams fails gracefully with a clear error message.
  - Students cannot mutate subjects (`403`).

---

## 3. Question Edit UI

**Requirement Source:** Feature 2 ("Full CRUD operations for questions") in [REQUIREMENTS-TRACEABILITY.md](file:///D:/RST_DevSprint_Ayush/docs/REQUIREMENTS-TRACEABILITY.md) (*Unconfirmed against primary PDF*).

### Existing Backend & Ownership
- **Controller:** [QuestionsController.cs](file:///D:/RST_DevSprint_Ayush/backend/Controllers/QuestionsController.cs) (`PUT /api/questions/{id}` with `[Authorize(Roles = "Admin,Examiner")]`).
- **Ownership & Validation:** [QuestionService.cs](file:///D:/RST_DevSprint_Ayush/backend/Services/QuestionService.cs#L86-L157) enforces `EnsureCanManage` (`Admin` or `question.CreatedByUserId == currentUserId`), validates non-empty prompt and options A–D, and checks `SubjectId` exists.
- **Frontend API Client:** `api.updateQuestion(id, data)` is **already present** in [client.js](file:///D:/RST_DevSprint_Ayush/frontend/src/api/client.js#L165-L169).

### Planned Changes
- **Affected Files:**
  - [ExaminerQuestionBankView.jsx](file:///D:/RST_DevSprint_Ayush/frontend/src/components/examiner/ExaminerQuestionBankView.jsx)
  - New test file: `tests/ExamSphere.Tests/QuestionsControllerTests.cs`
- **API Design:** Reuse existing `PUT /api/questions/{id}` (`UpdateQuestionRequestDto`).
- **UI Changes:**
  - Add an `Edit` button next to `Delete` in the `My Questions` table in `ExaminerQuestionBankView.jsx`.
  - Clicking `Edit` populates the question form (or opens an inline edit panel) with `subjectId`, `prompt`, `optionA`–`optionD`, `correctOption`, `marks`, `difficulty`, changing the submit button to `Save Changes` + `Cancel Edit`.
  - On submit, call `api.updateQuestion(editingQuestionId, payload)`, reset edit state, show success notice, and call `onDataChanged()`.
- **Data Integrity Consideration:**
  - Currently, `QuestionService.UpdateAsync` allows editing a question even if it is already linked via `ExamQuestions`. Changing `Marks` or `CorrectOption` on a question used in a live/completed exam could create discrepancies with `Examination.TotalMarks` or historical grading.
  - **Recommendation:** Display a non-blocking warning in the UI (or confirm if `QuestionService` should block `Marks`/`CorrectOption` changes when `ExamQuestions` exist).
- **Validation Rules:**
  - Non-empty `prompt`, `optionA`, `optionB`, `optionC`, `optionD`; `marks` integer `1..100`; valid `correctOption` (`A`–`D`) and `difficulty` (`Easy`, `Medium`, `Hard`).
- **Tests:**
  - `QuestionsControllerTests.cs`:
    - Negative auth: Anonymous -> `401`, Student -> `403`, Examiner B editing/deleting Examiner A's question -> `403`.
    - Owner Examiner or Admin can update question (`200`) and updated fields persist.
    - Deleting a question referenced by `ExamQuestions` -> `409 Conflict`.
- **Migration Needs:** None.
- **Acceptance Criteria:**
  - Examiners can edit their own questions in the UI and see updated values immediately.
  - Cross-examiner edit/delete attempts are rejected with `403 Forbidden`.

---

## 4. Results Publication Controls (Conditional — Unconfirmed)

**Requirement Source:** Feature 5 ("Students view own results when published; Examiners view managed exam results; Admins view all") in [REQUIREMENTS-TRACEABILITY.md](file:///D:/RST_DevSprint_Ayush/docs/REQUIREMENTS-TRACEABILITY.md) (*Unconfirmed against primary PDF*).

### Current State
- [Examination.cs](file:///D:/RST_DevSprint_Ayush/backend/Models/Examination.cs) has `IsPublished` (controls exam visibility to students), but **no separate `ResultsPublished` property**.
- [AttemptService.cs](file:///D:/RST_DevSprint_Ayush/backend/Services/AttemptService.cs#L248-L289) returns all finalized attempts (`Status != AttemptStatus.InProgress`) in `GetMyResultsAsync` and `GetAttemptResultAsync` immediately upon submission/auto-finalization.

### Planned Design *(Implement ONLY if official PDF confirms separate result-release control)*
- **Affected Files:**
  - `backend/Models/Examination.cs` (`public bool ResultsPublished { get; set; } = true;` or `false` per PDF rule)
  - New EF Core migration: `AddExaminationResultsPublished`
  - `backend/DTOs/Examinations/ExaminationDtos.cs` (add `ResultsPublished` to DTOs + `PublishResultsRequestDto`)
  - `backend/Controllers/ExaminationsController.cs` (`PATCH /api/examinations/{id}/results-publish`)
  - `backend/Services/ExaminationService.cs` (`SetResultsPublishedAsync` with `EnsureCanManage`)
  - `backend/Services/AttemptService.cs` (filter `GetMyResultsAsync` by `a.Examination.ResultsPublished`; in `GetAttemptResultAsync` and `SubmitAttemptAsync` response, omit/hide score or return pending status if `!exam.ResultsPublished`)
  - `frontend/src/api/client.js`, `ExaminerExamsView.jsx`, `ResultView.jsx`, `DashboardView.jsx`
- **Acceptance Criteria (if required):**
  - When `ResultsPublished == false`, students cannot view scores/pass-fail via `GET /api/results/my` or `GET /api/attempts/{id}/result`.
  - Examiners (for own exams) and Admins can toggle result publication; negative auth returns `403` for Students and non-owner Examiners.

---

## 5. Other Confirmed Mandatory Gaps (per `REQUIREMENTS-TRACEABILITY.md`, Unconfirmed against Primary PDF)

### 5A. Admin Dashboard Metrics, Results & Activity Logs
**Current Gap:** [AdminDashboardView.jsx](file:///D:/RST_DevSprint_Ayush/frontend/src/components/AdminDashboardView.jsx) only shows 4 counts (`Total Students`, `Total Examiners`, `Total Subjects`, `Total Examinations`) and the User Management table. It does **not** display:
- Upcoming / Active / Completed exam counts
- Exam-wise participation counts
- Results & pass/fail summary
- Student-wise activity logs & event counts

**Planned Changes (Reusing Existing Architecture):**
- **Backend:**
  - Existing endpoints `/api/examinations`, `/api/examinations/{id}/results`, `/api/examinations/{id}/activity`, `/api/examinations/{id}/activity/summary`, and `/api/examinations/{id}/activity/export` **already authorize `UserRole.Admin`**!
  - Optional lightweight addition: `GET /api/examinations/admin-overview` (or extending `ExaminationSummaryDto` / adding `AdminDashboardSummaryDto` in `ExaminationsController` with `[Authorize(Roles = "Admin")]`) to return `upcomingExams`, `activeExams`, `completedExams`, and per-exam participation/pass-fail counts in a single query without N+1 calls.
- **Frontend:**
  - Refactor `AdminDashboardView.jsx` into a tabbed layout (matching `ExaminerDashboardView.jsx`):
    - **Overview & Users** (existing stats + upcoming/active/completed exam breakdown + User Management)
    - **Examinations & Participation** (all exams table with assigned/attempted counts)
    - **Results** (reuse [ExaminerResultsAndMonitoringView.jsx](file:///D:/RST_DevSprint_Ayush/frontend/src/components/examiner/ExaminerResultsAndMonitoringView.jsx) with `mode="results"`)
    - **Activity Monitoring** (reuse `ExaminerResultsAndMonitoringView.jsx` with `mode="monitoring"`)
- **Tests:** Add Admin authorization and summary count tests in `ExaminationServiceTests.cs` or a new `AdminDashboardTests.cs`.

### 5B. Submission, Environment, Documentation & Verification Deliverables
Per Section 2 of [REQUIREMENTS-TRACEABILITY.md](file:///D:/RST_DevSprint_Ayush/docs/REQUIREMENTS-TRACEABILITY.md) (*Unconfirmed against primary PDF*):
1. **`backend/.env.example`:** Missing (`frontend/.env.example` exists). Create `backend/.env.example` with placeholder keys (`ConnectionStrings__DefaultConnection`, `Jwt__Key`, `Jwt__Issuer`, `Jwt__Audience`, `Jwt__ExpiryMinutes`) — no real secrets.
2. **Postman Collection:** Create `docs/ExamSphere.postman_collection.json` covering all 9 endpoint groups (Auth, Users, Subjects, Questions, Examinations, Attempts, Answers, Results, Monitoring) and the required demo scenarios.
3. **Documentation Files:**
   - `docs/ER-DIAGRAM.md` (Mermaid ER diagram of all 10 entities in `AppDbContext`)
   - `docs/HOW-TO-RUN.md` (PostgreSQL setup, `dotnet ef database update`, `dotnet user-secrets`, backend & frontend run commands)
   - `docs/API-DOCUMENTATION.md` (unified index/reference linking `examiner-api.md`, `attempts-api.md`, `monitoring-api.md`, plus `Auth` & `Users`)
   - Update `README.md` with architecture/schema overview, endpoints summary, and screenshots.
   - Update `docs/REQUIREMENTS-TRACEABILITY.md` to reflect implemented `UsersController` & `AdminDashboardView` user management.
4. **Database & Live E2E Verification:**
   - Run `dotnet ef database update` against local PostgreSQL to apply all 5 migrations (including `AddExamActivityLogs` and `AddMonitoringReviewAndCameraFields`).
   - Execute full live browser + PostgreSQL E2E walkthrough across Admin, Examiner, and Student roles.
   - Verify GitHub repo visibility (`public`) and collaborator (`ricrbhopal`).
