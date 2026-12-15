namespace ExamSphere.Api.Models;

/// <summary>
/// Application user roles used for role-based authorization.
/// </summary>
public enum UserRole
{
    Admin = 1,
    Examiner = 2,
    Student = 3
}

public enum DifficultyLevel
{
    Easy = 1,
    Medium = 2,
    Hard = 3
}

public enum McqOption
{
    A = 1,
    B = 2,
    C = 3,
    D = 4
}

public enum AssignmentStatus
{
    Assigned = 1,
    InProgress = 2,
    Submitted = 3,
    Evaluated = 4
}

public enum AttemptStatus
{
    InProgress = 1,
    Submitted = 2,
    AutoSubmitted = 3
}

public enum ActivityEventType
{
    TabHidden = 1,
    WindowBlur = 2,
    FullscreenExit = 3,
    CopyAttempt = 4,
    PasteAttempt = 5,
    ContextMenu = 6,
    WindowFocus = 7,
    CameraPermissionDenied = 8,
    CameraUnavailable = 9,
    FaceAbsent = 10,
    MultipleFaces = 11
}

public enum ActivityReviewStatus
{
    Unreviewed = 1,
    Reviewed = 2,
    Dismissed = 3,
    RequiresFollowUp = 4
}
