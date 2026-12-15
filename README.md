# ExamSphere

Online Examination & Monitoring System — React + Vite frontend and ASP.NET Core (`.NET 10`) Web API backend with PostgreSQL (`EF Core` + `Npgsql`) and JWT Bearer authentication.

## Tech Stack

- **Frontend:** React 19 + Vite 8 (JavaScript), `@mediapipe/tasks-vision` (optional local webcam face-presence signals)
- **Backend:** C# + ASP.NET Core Web API (`.NET 10`)
- **ORM & Database:** Entity Framework Core 10 + PostgreSQL (`Npgsql.EntityFrameworkCore.PostgreSQL`)
- **Authentication & Security:** JWT Bearer (`Microsoft.AspNetCore.Authentication.JwtBearer`), PBKDF2 password hashing (`PasswordHasher<User>`), role-based authorization (`Admin`, `Examiner`, `Student`)
- **API Docs & Testing:** Swagger / OpenAPI (`Swashbuckle.AspNetCore`), Postman Collection v2.1 ([docs/ExamSphere.postman_collection.json](docs/ExamSphere.postman_collection.json)), xUnit + `Microsoft.AspNetCore.Mvc.Testing` (backend), Vitest + Testing Library + oxlint (frontend)

## Project Structure

- `backend/` — ASP.NET Core Web API (`Controllers/`, `Services/`, `DTOs/`, `Models/`, `Data/`, `Middleware/`, `Migrations/`, `Extensions/`, `Exceptions/`)
- `frontend/` — React + Vite client application (`src/components/`, `src/hooks/`, `src/utils/`, `src/api/`, `src/config/`)
- `tests/` — Backend xUnit test suite (`tests/ExamSphere.Tests/`)
- `docs/` — Submission documentation, API reference, architecture, ER diagram, and Postman collection

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download) (`10.0.x`)
- [Node.js](https://nodejs.org/) (v20+ recommended) and `npm`
- [PostgreSQL](https://www.postgresql.org/) (running locally or via Docker)
- EF Core CLI tool (`dotnet tool install --global dotnet-ef`)

## Configuration & Secrets Setup

No real passwords, JWT keys, or connection strings are committed to this repository.

1. Create a PostgreSQL database named `examsphere`:

```sql
CREATE DATABASE examsphere;
```

2. Configure `ConnectionStrings:DefaultConnection`, `Jwt:Key` (minimum 32 characters), and local-only `DemoUsers:*Password` values using **`dotnet user-secrets`**:

```powershell
cd backend
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=examsphere;Username=postgres;Password=<YOUR_POSTGRES_PASSWORD>"
dotnet user-secrets set "Jwt:Key" "<REPLACE_WITH_LOCAL_RANDOM_SECRET_MIN_32_CHARS>"
dotnet user-secrets set "DemoUsers:AdminPassword" "<YOUR_LOCAL_ADMIN_PASSWORD>"
dotnet user-secrets set "DemoUsers:ExaminerPassword" "<YOUR_LOCAL_EXAMINER_PASSWORD>"
dotnet user-secrets set "DemoUsers:StudentPassword" "<YOUR_LOCAL_STUDENT_PASSWORD>"
```

Alternatively, provide these via environment variables (`ConnectionStrings__DefaultConnection`, `Jwt__Key`, `DemoUsers__AdminPassword`, etc.).

3. Apply EF Core migrations:

```powershell
cd backend
dotnet ef database update
```

4. Configure the frontend API base URL:

```powershell
cd frontend
Copy-Item .env.example .env
```

`frontend/.env.example` defaults `VITE_API_BASE_URL` to `http://localhost:5093`.

## Run Commands

### Backend API

```powershell
cd backend
dotnet run
```

- HTTP URL: `http://localhost:5093`
- Swagger UI (Development): `http://localhost:5093/swagger`
- Health Check: `GET http://localhost:5093/api/health`

### Frontend Client

```powershell
cd frontend
npm install
npm run dev
```

- React App URL: `http://localhost:5173`

## Test & Verification Commands

```powershell
# Backend build and unit/integration tests
dotnet build backend/ExamSphere.Api.csproj
dotnet test tests/ExamSphere.Tests/ExamSphere.Tests.csproj

# Frontend lint, unit tests, and production build
cd frontend
npm run lint
npm test
npm run build
```

## Demo Workflow (Local Development)

1. **Seed local demo accounts:** In `Development`, `DbSeeder.SeedDemoUsersAsync` seeds `admin@examsphere.local`, `examiner@examsphere.local`, and `student@examsphere.local` on startup if they do not exist and `DemoUsers:*Password` is configured. You can also trigger this via `POST /api/dev/seed-users` (returns `404` outside `Development`).
2. **Admin:** Sign in as Admin to manage users via `GET/POST/PUT /api/users` and `PATCH /api/users/{id}/status`.
3. **Examiner:** Sign in as Examiner, create a Subject (`POST /api/subjects`), create 4-option MCQ Questions (`POST /api/questions`), create an Examination (`POST /api/examinations`), assign Students (`POST /api/examinations/{id}/assignments`), and publish (`PATCH /api/examinations/{id}/publish`).
4. **Student:** Sign in as Student, view assigned exams (`GET /api/examinations/assigned`), start an attempt (`POST /api/examinations/{examinationId}/attempts/start`), autosave answers (`PUT /api/attempts/{attemptId}/answers`), optionally log browser/camera signals (`POST /api/attempts/{attemptId}/activity`), and submit (`POST /api/attempts/{attemptId}/submit`).
5. **Review & Monitoring:** Sign in as Examiner/Admin to inspect results (`GET /api/examinations/{examinationId}/results`), review activity logs (`GET /api/examinations/{examinationId}/activity`, `GET .../summary`, `PATCH .../review`), or export CSV (`GET .../activity/export`).

## Known Limitations

- **Single attempt per student per exam:** `ExamAttempt` enforces a unique index on `(ExaminationId, StudentId)`. In `Development`, `POST /api/dev/reset-student-attempt` resets a demo student's attempt for repeated testing.
- **MCQ-only question format:** Questions are strictly 4-option MCQs (`OptionA`–`OptionD`, `CorrectOption` in `A`–`D`).
- **Browser & webcam monitoring scope:** Monitoring observes browser events (`visibilitychange`, `blur`, `fullscreenchange`, `copy`, `paste`, `contextmenu`, `focus`) and optional client-side MediaPipe face-presence signals. It cannot prevent secondary devices or OS-level shortcuts, and monitoring failures never block answer saving or exam submission.
- **No self-registration:** There is no public registration endpoint; accounts are provisioned by an `Admin` or via local `Development` seeding.

## Documentation Index

- [How to Run](docs/HOW-TO-RUN.md)
- [API Documentation](docs/API-DOCUMENTATION.md)
- [Architecture](docs/ARCHITECTURE.md)
- [ER Diagram](docs/ER-DIAGRAM.md)
- [Examiner & Student API Reference](docs/examiner-api.md)
- [Attempts & Results API Reference](docs/attempts-api.md)
- [Monitoring API Reference](docs/monitoring-api.md)
- [Postman Collection v2.1](docs/ExamSphere.postman_collection.json)
