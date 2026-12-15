# ExamSphere Architecture

## 1. Repository Layout

```text
RST_DevSprint_Ayush/
├── backend/                        # ASP.NET Core Web API (.NET 10)
│   ├── Controllers/                # HTTP endpoints (Auth, Users, Subjects, Questions, Examinations, Attempts, Results, Monitoring, Health, Dev)
│   ├── Services/                   # Business logic, scoring, monitoring, priority calculation, background finalizer
│   ├── DTOs/                       # Request and response contracts (with DataAnnotations validation)
│   ├── Models/                     # EF Core domain entities and enums
│   ├── Data/                       # AppDbContext and DbSeeder
│   ├── Middleware/                 # GlobalExceptionMiddleware
│   ├── Exceptions/                 # AppException hierarchy mapped to HTTP status codes
│   ├── Extensions/                 # ClaimsPrincipalExtensions (GetUserId, GetUserRole)
│   ├── Migrations/                 # EF Core PostgreSQL migrations
│   ├── Program.cs                  # DI, Swagger, JWT Bearer, CORS, and middleware pipeline
│   └── appsettings*.json           # Environment configuration
├── frontend/                       # React 19 + Vite 8 client application
│   └── src/
│       ├── api/                    # HTTP client wrapper (client.js)
│       ├── components/             # Role dashboards, exam runner, instructions, results, examiner views
│       ├── config/                 # Monitoring thresholds and config
│       ├── hooks/                  # useExamMonitoring, useWebcamMonitoring
│       ├── utils/                  # examUtils, facePresenceMonitor (MediaPipe)
│       └── __tests__/              # Vitest frontend tests
├── tests/
│   └── ExamSphere.Tests/           # xUnit unit and WebApplicationFactory integration tests
└── docs/                           # API docs, ER diagram, architecture, and Postman collection
```

## 2. Backend Request Pipeline & Layers

1. **Global Exception Middleware (`GlobalExceptionMiddleware`)**: Wraps the entire HTTP pipeline. Maps `AppException` subclasses (`BadRequestException` -> 400, `ForbiddenException` -> 403, `NotFoundException` -> 404, `ConflictException` -> 409, `TooManyRequestsException` -> 429) to `ApiErrorResponse` JSON. Unhandled exceptions return `500` (with `detail` only in `Development`).
2. **Model Validation (`ConfigureApiBehaviorOptions`)**: Invalid `[ApiController]` model states return `400 Bad Request` formatted as `ApiErrorResponse` with field-level `errors`.
3. **JSON Serialization**: `JsonStringEnumConverter` serializes and deserializes all enums (`UserRole`, `McqOption`, `DifficultyLevel`, `AssignmentStatus`, `AttemptStatus`, `ActivityEventType`, `ActivityReviewStatus`) as strings.
4. **Authentication & Authorization**:
   - JWT Bearer (`Microsoft.AspNetCore.Authentication.JwtBearer`) validates `Issuer`, `Audience`, `Lifetime`, and `IssuerSigningKey`.
   - Role-based `[Authorize(Roles = ...)]` attributes enforce `Admin`, `Examiner`, and `Student` access at the controller/action level.
   - Service-layer ownership checks ensure Examiners only read/modify their own questions, examinations, results, and monitoring logs, while `Admin` has cross-examiner visibility.
5. **Controllers -> Services -> `AppDbContext`**:
   - Controllers remain thin and extract the caller's identity via `User.GetUserId()` and `User.GetUserRole()`.
   - Services (`AuthService`, `UserService`, `SubjectService`, `QuestionService`, `ExaminationService`, `AttemptService`, `MonitoringService`, `HealthService`) encapsulate transactions, validation, scoring, and DTO projection.
6. **Background Service (`ExpiredAttemptFinalizerService`)**:
   - Runs as an `IHostedService` (`BackgroundService`) every 30 seconds.
   - Calls `IAttemptService.FinalizeExpiredAttemptsAsync` to auto-submit and evaluate overdue `InProgress` attempts even if a student closes their browser.

## 3. Security & Answer-Leakage Prevention

- **Password Storage**: Uses ASP.NET Core Identity `PasswordHasher<User>` (PBKDF2 with random salt). `PasswordHash` is never included in any DTO.
- **Student Answer Protection**:
  - `StudentQuestionDto` and `StudentExamPaperDto` intentionally omit `CorrectOption`.
  - `ExamAttemptDto` returns `StudentQuestionDto` items and `SavedAnswerDto` items without `CorrectOption`.
  - Scoring happens exclusively on the server in `AttemptService` upon submission or deadline expiration.

## 4. Monitoring & Review Priority Architecture

- **Client-Side Capture**: `useExamMonitoring` captures browser events (`TabHidden`, `WindowBlur`, `WindowFocus`, `FullscreenExit`, `CopyAttempt`, `PasteAttempt`, `ContextMenu`) and `useWebcamMonitoring` + `facePresenceMonitor` optionally emit camera/face-presence signals (`CameraPermissionDenied`, `CameraUnavailable`, `FaceAbsent`, `MultipleFaces`) when `RequireCameraMonitoring` is enabled.
- **Ingestion Safeguards (`MonitoringService`)**:
  - Only accepts events for an `InProgress` attempt owned by the authenticated student.
  - Enforces a 3-second duplicate cooldown per `(ExamAttemptId, EventType)` and a cap of 200 persisted events per attempt (returning `429 Too Many Requests` when exceeded), plus idempotent `ClientEventId` deduplication.
  - Request body size limits (`[RequestSizeLimit(4096)]` single, `[RequestSizeLimit(16384)]` batch).
- **Deterministic Review Priority (`ReviewPriorityCalculator`)**:
  - Computes a weighted score and label (`Low review priority` for 0–7, `Needs review` for 8–17, `High review priority` for 18+) from un-dismissed events, with a +4 bonus when 3+ distinct signal types occur and a cap at `Low review priority` for a single isolated signal.
  - Produces review priority guidance only — never an automated cheating verdict or mark penalty.
- **Audit Trail**: `PATCH /api/examinations/{examinationId}/activity/{logId}/review` updates `ReviewStatus` and appends an immutable `ExamActivityReviewAudit` record.
