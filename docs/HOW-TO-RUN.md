# How to Run ExamSphere Locally

This guide covers local setup, database migrations, running the backend and frontend, executing tests, and importing the Postman collection.

## 1. Prerequisites

- **.NET 10 SDK** (`10.0.x`)
- **Node.js** (v20+ recommended) and **npm**
- **PostgreSQL** (local service or Docker container)
- **EF Core CLI**:
  ```powershell
  dotnet tool install --global dotnet-ef
  ```

## 2. Database & User Secrets Setup

1. Start PostgreSQL and create the `examsphere` database:
   ```sql
   CREATE DATABASE examsphere;
   ```

2. From `backend/`, initialize `dotnet user-secrets` and set your local connection string, JWT signing key (at least 32 characters), and local demo passwords:
   ```powershell
   cd backend
   dotnet user-secrets init
   dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=examsphere;Username=postgres;Password=<YOUR_POSTGRES_PASSWORD>"
   dotnet user-secrets set "Jwt:Key" "<REPLACE_WITH_LOCAL_RANDOM_SECRET_MIN_32_CHARS>"
   dotnet user-secrets set "DemoUsers:AdminPassword" "<YOUR_LOCAL_ADMIN_PASSWORD>"
   dotnet user-secrets set "DemoUsers:ExaminerPassword" "<YOUR_LOCAL_EXAMINER_PASSWORD>"
   dotnet user-secrets set "DemoUsers:StudentPassword" "<YOUR_LOCAL_STUDENT_PASSWORD>"
   ```
   > **Note:** `AuthService` rejects JWT keys shorter than 32 characters. Never commit real passwords or keys to `appsettings.json` or `appsettings.Development.json`. If multiple PostgreSQL instances are installed locally (e.g., port `5432` vs `5433`) or you use a custom database name (e.g., `examsphere_db`), ensure `ConnectionStrings:DefaultConnection` matches your intended PostgreSQL instance before running migrations.

3. Apply EF Core migrations to PostgreSQL:
   ```powershell
   cd backend
   dotnet ef database update
   ```
   Existing migrations in `backend/Migrations/`:
   - `20261215061826_InitialCreate`
   - `20261215070322_AddExaminationPassingMarksAndOptionalDuration`
   - `20261215070903_AddExamAttemptsAndStudentAnswers`
   - `20261215090915_AddExamActivityLogs`
   - `20261215120156_AddMonitoringReviewAndCameraFields`

## 3. Running the Backend

```powershell
cd backend
dotnet run
```

- **HTTP base URL:** `http://localhost:5093` (from `backend/Properties/launchSettings.json`)
- **HTTPS base URL (https profile):** `https://localhost:7110`
- **Swagger UI:** `http://localhost:5093/swagger` (enabled in `Development`)
- **Health endpoint:** `GET http://localhost:5093/api/health`

In `Development`, startup automatically runs `DbSeeder.SeedDemoUsersAsync` (if PostgreSQL is reachable) to create `admin@examsphere.local`, `examiner@examsphere.local`, and `student@examsphere.local` using the passwords configured in `DemoUsers:*Password`. Existing accounts are never overwritten.

## 4. Running the Frontend

```powershell
cd frontend
Copy-Item .env.example .env
npm install
npm run dev
```

- **Frontend URL:** `http://localhost:5173`
- CORS in `backend/appsettings.Development.json` allows `http://localhost:5173` and `http://127.0.0.1:5173`.

## 5. Running Tests & Linters

### Backend Tests

```powershell
dotnet test tests/ExamSphere.Tests/ExamSphere.Tests.csproj
```

The test project (`ExamSphere.Tests`) uses `xUnit`, `Microsoft.AspNetCore.Mvc.Testing`, and `Microsoft.EntityFrameworkCore.Sqlite`.

### Frontend Checks

```powershell
cd frontend
npm run lint
npm test
npm run build
```

## 6. Using the Postman Collection

1. Open Postman and import `docs/ExamSphere.postman_collection.json`.
2. In the collection **Variables** tab:
   - Keep `baseUrl` as `http://localhost:5093` (or your active backend URL).
   - Set `adminPassword`, `examinerPassword`, and `studentPassword` to the local values you configured in `dotnet user-secrets`.
3. Run **Authentication -> Login as Admin / Examiner / Student**; the test script automatically saves the returned JWT into the `token` collection variable.
4. Run requests in order (`Subjects` -> `Questions` -> `Examinations` -> `Attempts and Answers` -> `Results` -> `Monitoring`). Collection test scripts capture `userId`, `subjectId`, `questionId`, `examinationId`, `studentId`, `attemptId`, and `activityLogId` automatically on creation.

## 7. Known Limitations

- `POST /api/dev/seed-users` and `POST /api/dev/reset-student-attempt` return `404 Not Found` when `ASPNETCORE_ENVIRONMENT` is not `Development`.
- Each student can only have one `ExamAttempt` per `Examination` unless reset via the dev-only endpoint.
- Webcam face-presence monitoring (`@mediapipe/tasks-vision`) requires browser camera permission and HTTPS or `localhost`.
