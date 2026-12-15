# ExamSphere — Database & EF Core Migration Audit

**Audit Date:** 2026-12-15  
**Scope:** Read-only EF Core & PostgreSQL safety audit (`D:\RST_DevSprint_Ayush`). No migrations were applied and no database records or application files were modified.

---

## 1. EF Core & Startup Configuration

- **Database Provider:** `Npgsql.EntityFrameworkCore.PostgreSQL` (`10.0.0`) with `Microsoft.EntityFrameworkCore.Design` (`10.0.0`) in `backend/ExamSphere.Api.csproj` (`net10.0`).
- **DbContext:** `ExamSphere.Api.Data.AppDbContext` (`backend/Data/AppDbContext.cs`), registered in `backend/Program.cs` via `builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString))`.
- **Target Database (credentials omitted):**
  - `appsettings.json` has `"ConnectionStrings": { "DefaultConnection": "" }`.
  - Environment variable `ConnectionStrings__DefaultConnection` is not set.
  - `.NET User Secrets` (`UserSecretsId`: `9f73869e-c21d-475e-b8dc-3b24a8f5eee3`) configures:
    - `Host=localhost;Port=5433;Database=examsphere_db;Username=postgres`
- **Startup Migration Behavior:** `backend/Program.cs` checks `await db.Database.CanConnectAsync()` in `Development` and runs `DbSeeder.SeedDemoUsersAsync(...)` inside a `try/catch`. It does **not** call `db.Database.MigrateAsync()` automatically at startup.

---

## 2. Database Reachability & Migration Status

- **PostgreSQL Connection Status:** **REACHABLE** (verified by running `dotnet ef migrations list --no-build` from `backend/`, which connected to `examsphere_db` and queried `"__EFMigrationsHistory"` in 66 ms, exit code `0`).
- **Model Snapshot Sync:** `dotnet ef migrations has-pending-model-changes --no-build` returned exit code `0` (`No changes have been made to the model since the last migration.`).

### Migration History (`__EFMigrationsHistory` vs. `backend/Migrations/`)

| Migration ID | Status | Purpose |
| --- | --- | --- |
| `20261215061826_InitialCreate` | **Applied** | Core schema (`Users`, `Subjects`, `Questions`, `Examinations`, `ExamQuestions`, `ExamAssignments`). |
| `20261215070322_AddExaminationPassingMarksAndOptionalDuration` | **Applied** | Makes `Examinations.DurationMinutes` nullable and adds `Examinations.PassingMarks`. |
| `20261215070903_AddExamAttemptsAndStudentAnswers` | **Applied** | Creates `ExamAttempts` and `StudentAnswers` tables, FKs, and unique/query indexes. |
| `20261215090915_AddExamActivityLogs` | **Applied** | Creates `ExamActivityLogs` table, FKs, and indexes for attempt/exam activity queries. |
| `20261215120156_AddMonitoringReviewAndCameraFields` | **Pending** | Adds `Examinations.RequireCameraMonitoring`, adds monitoring review/idempotency/duration columns to `ExamActivityLogs`, and creates `ExamActivityReviewAudits`. |

---

## 3. Monitoring, Review, and Camera Migrations

1. **`20261215090915_AddExamActivityLogs` (Applied):**
   - Creates `ExamActivityLogs` (`Id`, `ExamAttemptId`, `ExaminationId`, `StudentId`, `EventType`, `Details`, `OccurredAtUtc`) with cascade deletes to `ExamAttempts`, `Examinations`, and `Users`.
   - Creates indexes on `(ExamAttemptId, EventType, OccurredAtUtc)`, `(ExamAttemptId, OccurredAtUtc)`, `(ExaminationId, StudentId, OccurredAtUtc)`, and `StudentId`.
2. **`20261215120156_AddMonitoringReviewAndCameraFields` (Pending):**
   - Adds `RequireCameraMonitoring` (`boolean`, non-null, default `false`) to `Examinations`.
   - Adds `ClientEventId` (`uuid`, nullable), `DurationSeconds` (`integer`, nullable), `ReviewStatus` (`character varying(25)`, non-null, default `""`), `ReviewedAtUtc` (`timestamp with time zone`, nullable), `ReviewedByUserId` (`uuid`, nullable), and `ReviewerNotes` (`character varying(500)`, nullable) to `ExamActivityLogs`.
   - Creates `ExamActivityReviewAudits` table (`Id`, `ExamActivityLogId`, `ReviewerUserId`, `PreviousStatus`, `NewStatus`, `Notes`, `ReviewedAtUtc`).
   - Adds unique index `IX_ExamActivityLogs_ExamAttemptId_ClientEventId` and FK `FK_ExamActivityLogs_Users_ReviewedByUserId` (`OnDelete: SetNull`).

---

## 4. Risks & Schema Mismatches

1. **Runtime Schema Mismatch Until Applied (High):**
   - Because `20261215120156_AddMonitoringReviewAndCameraFields` is **Pending**, the current code in `AppDbContext` expects columns (`Examinations.RequireCameraMonitoring`, `ExamActivityLogs.ReviewStatus`, `ClientEventId`, `DurationSeconds`, etc.) and table (`ExamActivityReviewAudits`) that do not yet exist in `examsphere_db`. Any API request touching `Examinations`, `ExamActivityLogs`, or `ExamActivityReviewAudits` against the live PostgreSQL database will fail with PostgreSQL missing-column (`42703`) or missing-relation (`42P01`) errors until the migration is applied.
2. **`ReviewStatus` Default Value Risk on Existing Rows (Medium):**
   - In `20261215120156_AddMonitoringReviewAndCameraFields.cs`, `ExamActivityLogs.ReviewStatus` is defined with `defaultValue: ""` (empty string), whereas `AppDbContext` maps `ReviewStatus` with `HasConversion<string>()` and `ExamActivityLog` defaults it to `ActivityReviewStatus.Unreviewed`.
   - If `ExamActivityLogs` already contains rows before this migration is applied, those existing rows will receive `""` in `ReviewStatus`, which is not a valid `ActivityReviewStatus` enum member and will throw an `ArgumentException` when EF Core materializes those rows.
   - Note: PostgreSQL treats `NULL` values as distinct in standard unique indexes, so existing rows with `ClientEventId IS NULL` will not conflict with `IX_ExamActivityLogs_ExamAttemptId_ClientEventId`.
3. **Destructive Operations Check (Pass):**
   - None of the 5 `Up()` methods contain `DropTable`, `DropColumn`, `Sql("DELETE...")`, or `Sql("TRUNCATE...")`. (`Down()` methods contain standard rollback drops only.)

---

## 5. Safe Command to Apply Pending Migrations (Not Executed)

Run from `D:\RST_DevSprint_Ayush\backend`:

```powershell
dotnet ef database update
```

*(Or from the repository root `D:\RST_DevSprint_Ayush`: `dotnet ef database update --project backend/ExamSphere.Api.csproj`)*

---

## 6. Recommended Next Action

1. Apply the pending migration using `dotnet ef database update` from `backend/`.
2. Immediately verify whether `ExamActivityLogs` has any pre-existing rows with `ReviewStatus = ''`, and if so, update them to `'Unreviewed'` so EF Core enum conversion succeeds cleanly.
3. Re-run `dotnet ef migrations list --no-build` to confirm all 5 migrations show as applied.
