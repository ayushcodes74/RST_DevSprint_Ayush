# ExamSphere Examiner & Student API Reference

## Subjects (`/api/subjects`)

| Method | Route | Allowed Roles | Description |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/subjects` | `Admin`, `Examiner`, `Student` | List all subjects |
| `GET` | `/api/subjects/{id}` | `Admin`, `Examiner`, `Student` | Get a subject by ID |
| `POST` | `/api/subjects` | `Admin`, `Examiner` | Create a subject (unique `code`) |
| `PUT` | `/api/subjects/{id}` | `Admin`, `Examiner` | Update a subject |
| `DELETE` | `/api/subjects/{id}` | `Admin`, `Examiner` | Delete a subject (blocked if in use) |

## MCQ Questions (`/api/questions`)

| Method | Route | Allowed Roles | Ownership | Description |
| :--- | :--- | :--- | :--- | :--- |
| `GET` | `/api/questions?subjectId=` | `Admin`, `Examiner` | Examiner sees own | List MCQ questions |
| `GET` | `/api/questions/{id}` | `Admin`, `Examiner` | Examiner sees own | Get question details |
| `POST` | `/api/questions` | `Admin`, `Examiner` | Creator owns | Create 4-option MCQ (`A`–`D`), marks, difficulty |
| `PUT` | `/api/questions/{id}` | `Admin`, `Examiner` | Creator or Admin | Update MCQ question |
| `DELETE` | `/api/questions/{id}` | `Admin`, `Examiner` | Creator or Admin | Delete question (blocked if used in an exam) |

## Examinations & Assignments (`/api/examinations`)

| Method | Route | Allowed Roles | Ownership | Description |
| :--- | :--- | :--- | :--- | :--- |
| `GET` | `/api/examinations` | `Admin`, `Examiner` | Examiner sees own | List examinations |
| `GET` | `/api/examinations/{id}` | `Admin`, `Examiner` | Creator or Admin | Get exam with questions & assigned students |
| `POST` | `/api/examinations` | `Admin`, `Examiner` | Creator owns | Create exam; auto-calculates or validates `totalMarks` |
| `PUT` | `/api/examinations/{id}` | `Admin`, `Examiner` | Creator or Admin | Update exam & selected questions |
| `PATCH` | `/api/examinations/{id}/publish` | `Admin`, `Examiner` | Creator or Admin | Publish or unpublish exam |
| `DELETE` | `/api/examinations/{id}` | `Admin`, `Examiner` | Creator or Admin | Delete exam |
| `POST` | `/api/examinations/{id}/assignments` | `Admin`, `Examiner` | Creator or Admin | Assign student user IDs to exam |
| `DELETE` | `/api/examinations/{id}/assignments/{studentId}` | `Admin`, `Examiner` | Creator or Admin | Remove a student assignment |
| `GET` | `/api/examinations/assigned` | `Student` | Assigned student | List published exams assigned to the student |
| `GET` | `/api/examinations/{id}/paper` | `Student` | Assigned student | Get exam paper **without `correctOption`** |

## Manual Testing Checklist (Swagger / Postman)

1. Apply the new migration:
   ```powershell
   cd backend
   dotnet ef database update
   ```
2. Log in as Examiner via `POST /api/auth/login` (`examiner@examsphere.local`) and authorize Swagger with the JWT.
3. **Subjects:** Create a subject via `POST /api/subjects`; verify `GET /api/subjects` lists it; log in as `student@examsphere.local` and verify `POST /api/subjects` returns `403 Forbidden`.
4. **Questions:** As Examiner, create two 4-option MCQs via `POST /api/questions` (e.g., 5 marks each); verify invalid `correctOption` or empty options return `400 Bad Request`.
5. **Examinations & TotalMarks:** Create an exam via `POST /api/examinations` with those two question IDs and omit `totalMarks` -> verify `totalMarks` is calculated as `10`. Try again with `totalMarks: 99` -> verify `400 Bad Request`.
6. **Assignments & Publish:** Assign the demo student's `id` (from `POST /api/auth/login` as student) via `POST /api/examinations/{id}/assignments`, then publish via `PATCH /api/examinations/{id}/publish` (`{ "isPublished": true }`).
7. **Student Answer Protection:** Log in as `student@examsphere.local`, call `GET /api/examinations/assigned` and `GET /api/examinations/{id}/paper`, and confirm `correctOption` is **not present** in the JSON response.
8. **Ownership Check:** Attempt to `GET` or `PUT` an Examiner's question or exam using a different Examiner account -> verify `403 Forbidden`.
