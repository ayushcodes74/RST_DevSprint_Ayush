namespace ExamSphere.Api.Exceptions;

/// <summary>
/// Base exception for expected business/domain errors mapped to HTTP status codes.
/// </summary>
public abstract class AppException : Exception
{
    public int StatusCode { get; }

    protected AppException(int statusCode, string message) : base(message)
    {
        StatusCode = statusCode;
    }
}

public class NotFoundException : AppException
{
    public NotFoundException(string message) : base(StatusCodes.Status404NotFound, message) { }
}

public class ForbiddenException : AppException
{
    public ForbiddenException(string message) : base(StatusCodes.Status403Forbidden, message) { }
}

public class ConflictException : AppException
{
    public ConflictException(string message) : base(StatusCodes.Status409Conflict, message) { }
}

public class BadRequestException : AppException
{
    public BadRequestException(string message) : base(StatusCodes.Status400BadRequest, message) { }
}

public class TooManyRequestsException : AppException
{
    public TooManyRequestsException(string message) : base(StatusCodes.Status429TooManyRequests, message) { }
}
