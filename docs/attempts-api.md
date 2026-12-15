# ExamSphere Student Attempts, Submission & Results API

## Student Attempt & Answer Endpoints (`Student` role only)

| Method | Route | Description |
| :--- | :--- | :--- |
| `POST` | `/api/examinations/{examinationId}/attempts/start` | Start an attempt for an assigned, published exam within its schedule window |
| `GET` | `/api/examinations/{examinationId}/attempt` | Get the student's attempt for an exam (auto-finalizes if expired) |
| `GET` | `/api/attempts/{attemptId}` | Get active/completed attempt details and saved answers (never exposes `correctOption`) |
| `PUT` | `/api/attempts/{attemptId}/answers` | Save or update selected MCQ option (`A`, `B`, `C`, `D`) for a question in the exam |
| `GET` | `/api/attempts/{attemptId}/answers` | Retrieve the student's saved answers for an attempt |
| `POST` | `/api/attempts/{attemptId}/submit` | Submit and evaluate the attempt (idempotent; safe if called multiple times) |
| `GET` | `/api/attempts/{attemptId}/result` | Get the finalized result for a specific attempt |

## Results Endpoints

| Method | Route | Allowed Roles | Description |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/results/my` | `Student` | List all finalized results for the logged-in student |
| `GET` | `/api/examinations/{examinationId}/results` | `Admin`, `Examiner` | List finalized results for an exam (Examiner restricted to own exams; finalizes expired attempts first) |
