# ExamSphere Entity-Relationship Diagram

This diagram and schema reference reflect the Entity Framework Core models and constraints configured in `backend/Data/AppDbContext.cs`.

## ER Diagram

```mermaid
erDiagram
    User {
        uuid Id PK
        string FullName
        string Email UK
        string PasswordHash
        string Role "Admin | Examiner | Student"
        boolean IsActive
        datetime CreatedAtUtc
    }

    Subject {
        uuid Id PK
        string Name
        string Code UK
        string Description
        datetime CreatedAtUtc
    }

    Question {
        uuid Id PK
        uuid SubjectId FK
        uuid CreatedByUserId FK "nullable"
        string Prompt
        string OptionA
        string OptionB
        string OptionC
        string OptionD
        string CorrectOption "A | B | C | D"
        int Marks
        string Difficulty "Easy | Medium | Hard"
        datetime CreatedAtUtc
    }

    Examination {
        uuid Id PK
        string Title
        string Description
        uuid SubjectId FK
        uuid CreatedByUserId FK
        int DurationMinutes "nullable"
        int TotalMarks
        int PassingMarks
        datetime StartsAtUtc "nullable"
        datetime EndsAtUtc "nullable"
        boolean IsPublished
        boolean RequireCameraMonitoring
        datetime CreatedAtUtc
    }

    ExamQuestion {
        uuid Id PK
        uuid ExaminationId FK
        uuid QuestionId FK
        int QuestionOrder
    }

    ExamAssignment {
        uuid Id PK
        uuid ExaminationId FK
        uuid StudentId FK
        datetime AssignedAtUtc
        datetime StartedAtUtc "nullable"
        datetime SubmittedAtUtc "nullable"
        int Score "nullable"
        string Status "Assigned | InProgress | Submitted | Evaluated"
    }

    ExamAttempt {
        uuid Id PK
        uuid ExamAssignmentId FK "UK"
        uuid ExaminationId FK
        uuid StudentId FK
        string Status "InProgress | Submitted | AutoSubmitted"
        datetime StartedAtUtc
        datetime DeadlineUtc "nullable"
        datetime SubmittedAtUtc "nullable"
        int ObtainedMarks "nullable"
        boolean IsPassed "nullable"
        datetime EvaluatedAtUtc "nullable"
    }

    StudentAnswer {
        uuid Id PK
        uuid ExamAttemptId FK
        uuid QuestionId FK
        string SelectedOption "A | B | C | D"
        datetime UpdatedAtUtc
    }

    ExamActivityLog {
        uuid Id PK
        uuid ExamAttemptId FK
        uuid ExaminationId FK
        uuid StudentId FK
        string EventType
        uuid ClientEventId "nullable"
        int DurationSeconds "nullable"
        string Details "nullable"
        datetime OccurredAtUtc
        string ReviewStatus "Unreviewed | Reviewed | Dismissed | RequiresFollowUp"
        uuid ReviewedByUserId FK "nullable"
        datetime ReviewedAtUtc "nullable"
        string ReviewerNotes "nullable"
    }

    ExamActivityReviewAudit {
        uuid Id PK
        uuid ExamActivityLogId FK
        uuid ReviewerUserId FK
        string PreviousStatus
        string NewStatus
        string Notes "nullable"
        datetime ReviewedAtUtc
    }

    Subject ||--o{ Question : "categorizes"
    User ||--o{ Question : "creates (SetNull)"
    Subject ||--o{ Examination : "groups"
    User ||--o{ Examination : "creates (Restrict)"
    Examination ||--o{ ExamQuestion : "contains (Cascade)"
    Question ||--o{ ExamQuestion : "included in (Restrict)"
    Examination ||--o{ ExamAssignment : "assigned to (Cascade)"
    User ||--o{ ExamAssignment : "receives (Cascade)"
    ExamAssignment ||--|| ExamAttempt : "tracks (Cascade)"
    Examination ||--o{ ExamAttempt : "attempted in (Cascade)"
    User ||--o{ ExamAttempt : "takes (Cascade)"
    ExamAttempt ||--o{ StudentAnswer : "records (Cascade)"
    Question ||--o{ StudentAnswer : "answered by (Restrict)"
    ExamAttempt ||--o{ ExamActivityLog : "logs (Cascade)"
    Examination ||--o{ ExamActivityLog : "monitored for (Cascade)"
    User ||--o{ ExamActivityLog : "triggers (Cascade)"
    User ||--o{ ExamActivityLog : "reviews (SetNull)"
    ExamActivityLog ||--o{ ExamActivityReviewAudit : "audits (Cascade)"
    User ||--o{ ExamActivityReviewAudit : "performs (Restrict)"
```

## Unique Constraints & Key Indexes

| Entity | Index / Constraint | Purpose |
| :--- | :--- | :--- |
| `User` | `Email` (Unique) | Prevents duplicate user accounts |
| `Subject` | `Code` (Unique) | Enforces unique subject codes |
| `ExamQuestion` | `(ExaminationId, QuestionId)` (Unique) | Prevents adding the same question twice to an exam |
| `ExamAssignment` | `(ExaminationId, StudentId)` (Unique) | Prevents duplicate student assignments |
| `ExamAttempt` | `(ExaminationId, StudentId)` (Unique) | Enforces one attempt per student per exam |
| `ExamAttempt` | `ExamAssignmentId` (Unique) | 1:1 link between assignment and attempt |
| `ExamAttempt` | `(Status, DeadlineUtc)` | Optimizes `ExpiredAttemptFinalizerService` sweeps |
| `StudentAnswer` | `(ExamAttemptId, QuestionId)` (Unique) | Enforces one saved answer per question per attempt |
| `ExamActivityLog` | `(ExamAttemptId, ClientEventId)` (Unique) | Deduplicates retried client monitoring events |
| `ExamActivityLog` | `(ExamAttemptId, OccurredAtUtc)`, `(ExaminationId, StudentId, OccurredAtUtc)`, `(ExamAttemptId, EventType, OccurredAtUtc)` | Optimizes cooldown checks, filtering, and timeline queries |
| `ExamActivityReviewAudit` | `(ExamActivityLogId, ReviewedAtUtc)` | Orders immutable review audit entries |
