# ExamSphere

Online Examination & Monitoring System — React + Vite frontend and ASP.NET Core (.NET 10) Web API backend with PostgreSQL (EF Core + Npgsql) and JWT authentication.

## Tech Stack

- **Frontend:** React + Vite (JavaScript)
- **Backend:** C# + ASP.NET Core Web API (`.NET 10`)
- **ORM & Database:** Entity Framework Core + PostgreSQL (`Npgsql.EntityFrameworkCore.PostgreSQL`)
- **Authentication:** JWT Bearer (`Microsoft.AspNetCore.Authentication.JwtBearer`) + PBKDF2 password hashing (`PasswordHasher<User>`)
- **API Docs:** Swagger / OpenAPI (`Swashbuckle.AspNetCore`)

## Project Structure

- `frontend/` — React + Vite client application
- `backend/` — ASP.NET Core Web API (`Controllers`, `Services`, `DTOs`, `Models`, `Data`, `Middleware`, `Migrations`)
- `docs/` — Architecture and setup documentation

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download) (`10.0.x`)
- [Node.js](https://nodejs.org/) (v20+ recommended)
- [PostgreSQL](https://www.postgresql.org/) (running locally or via Docker)
- EF Core CLI tool (`dotnet tool install --global dotnet-ef`)

## Database & Secrets Setup (No Hardcoded Secrets)

1. Create a PostgreSQL database named `examsphere` (using `psql` or pgAdmin):

```sql
CREATE DATABASE examsphere;
```

2. Configure your connection string, JWT signing key (at least 32 characters), and development demo-user passwords using **`dotnet user-secrets`** (stored outside the repo):

```powershell
cd backend
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=examsphere;Username=postgres;Password=YOUR_POSTGRES_PASSWORD"
dotnet user-secrets set "Jwt:Key" "REPLACE_WITH_A_RANDOM_SECRET_AT_LEAST_32_CHARS"
dotnet user-secrets set "DemoUsers:AdminPassword" "Admin@123!"
dotnet user-secrets set "DemoUsers:ExaminerPassword" "Examiner@123!"
dotnet user-secrets set "DemoUsers:StudentPassword" "Student@123!"
```

Alternatively, you can pass these as environment variables (`ConnectionStrings__DefaultConnection`, `Jwt__Key`, `DemoUsers__AdminPassword`, etc.).

3. Apply the EF Core migrations to create all tables in PostgreSQL:

```powershell
cd backend
dotnet ef database update
```

## Demo Users (Development Only)

- In `Development`, the API safely seeds demo accounts (`admin@examsphere.local`, `examiner@examsphere.local`, `student@examsphere.local`) on startup **only if** they do not already exist and their `DemoUsers:*Password` values are configured. Existing passwords are never reset on restart.
- You can also trigger seeding manually in `Development` via `POST /api/dev/seed-users` (returns `404 Not Found` in non-Development environments).
- There is no public endpoint to self-register as `Admin`.

## Running the Backend

```powershell
cd backend
dotnet run
```

- HTTP URL: `http://localhost:5093`
- Swagger UI: `http://localhost:5093/swagger`
- Health Check: `GET http://localhost:5093/api/health`

## Using JWT Authentication in Swagger

1. Open `http://localhost:5093/swagger`.
2. Expand **`POST /api/auth/login`**, click **Try it out**, and send your email and password (e.g., `admin@examsphere.local` and the password you set in `DemoUsers:AdminPassword`).
3. Copy the `token` string from the JSON response.
4. Click the **Authorize** button (lock icon at the top right of Swagger UI), paste the token into the **Value** field (do not include the word `Bearer`), and click **Authorize**.
5. Test protected endpoints:
   - `GET /api/auth/me` (any authenticated user)
   - `GET /api/auth/admin-check` (requires `Admin` role; returns `403 Forbidden` for Examiner/Student)

## Running the Frontend

```powershell
cd frontend
npm install
npm run dev
```

- React App URL: `http://localhost:5173`
- Copy `frontend/.env.example` to `frontend/.env` to configure `VITE_API_BASE_URL`.

## Verifying Builds

```powershell
dotnet build backend/ExamSphere.Api.csproj
```

```powershell
cd frontend
npm run build
```
