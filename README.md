# ExamSphere

Online Examination & Monitoring System — initial project foundation with a React + Vite frontend and an ASP.NET Core (.NET 10) Web API backend.

## Tech Stack

- **Frontend:** React + Vite (JavaScript)
- **Backend:** C# + ASP.NET Core Web API (`.NET 10`)
- **API Docs:** Swagger / OpenAPI (`Swashbuckle.AspNetCore`)
- **Planned Next Steps:** Entity Framework Core + PostgreSQL, JWT Authentication, Postman collection

## Project Structure

- `frontend/` — React + Vite client application
- `backend/` — ASP.NET Core Web API (`Controllers`, `Services`, `DTOs`, `Models`, `Data`, `Middleware`)
- `docs/` — Architecture and setup documentation

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download) (`10.0.x`)
- [Node.js](https://nodejs.org/) (v20+ recommended; verified on v24.14.0)

## Running the Backend

From the repository root:

```powershell
cd backend
dotnet run
```

By default (via `backend/Properties/launchSettings.json`), the API listens on:
- HTTP: `http://localhost:5093`
- HTTPS: `https://localhost:7110`

Useful endpoints in `Development`:
- **Swagger UI:** `http://localhost:5093/swagger`
- **Health Check:** `GET http://localhost:5093/api/health`

## Running the Frontend

In a separate terminal from the repository root:

```powershell
cd frontend
npm install
npm run dev
```

Vite starts the React development server at `http://localhost:5173`.

To configure the API base URL for the frontend without hardcoding it, copy `frontend/.env.example` to `frontend/.env` and adjust `VITE_API_BASE_URL` if needed.

## Environment-Based Configuration & Secrets

- Non-secret defaults live in `backend/appsettings.json`.
- Local development settings (such as CORS allowed origins for `http://localhost:5173`) live in `backend/appsettings.Development.json`.
- Never commit real secrets (JWT keys, database passwords). Use `dotnet user-secrets`, environment variables, or git-ignored `appsettings.Local.json` / `.env` files.

## Verifying Builds

Backend:

```powershell
dotnet build backend/ExamSphere.Api.csproj
```

Frontend:

```powershell
cd frontend
npm run build
```
