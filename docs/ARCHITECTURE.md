# ExamSphere Architecture (Initial Setup)

## Folder Layout

```text
RST_DevSprint_Ayush/
├── backend/                 # ASP.NET Core Web API (.NET 10)
│   ├── Controllers/         # HTTP endpoints (e.g. HealthController)
│   ├── Services/            # Business logic (e.g. HealthService)
│   ├── DTOs/                # Request/response shapes sent over HTTP
│   ├── Models/              # Database entity classes (next phase)
│   ├── Data/                # EF Core DbContext & migrations (next phase)
│   ├── Middleware/          # Cross-cutting HTTP middleware (e.g. GlobalExceptionMiddleware)
│   ├── Program.cs           # App startup, DI, Swagger, CORS, pipeline
│   └── appsettings*.json    # Environment-based configuration
├── frontend/                # React + Vite (JavaScript)
└── docs/                    # Project & API documentation
```

## Request Flow

1. **Middleware (`GlobalExceptionMiddleware`)** wraps the request pipeline to catch unhandled errors and return a consistent JSON `ApiErrorResponse`.
2. **Controllers (`HealthController`)** receive HTTP requests and delegate work to **Services (`IHealthService`)**.
3. **DTOs (`HealthStatusDto`)** define the JSON contract returned to clients (React frontend, Swagger, Postman).
