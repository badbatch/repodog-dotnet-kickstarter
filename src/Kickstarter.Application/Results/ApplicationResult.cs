namespace Kickstarter.Application.Results;

public sealed record ApplicationResult<T>(ResultType ResultType, T? Value = default, string? Error = null)
{
    public bool Succeeded => ResultType is ResultType.Success or ResultType.Created or ResultType.NoContent;

    public static ApplicationResult<T> Success(T value)
    {
        return new ApplicationResult<T>(ResultType.Success, value);
    }

    public static ApplicationResult<T> Created(T value)
    {
        return new ApplicationResult<T>(ResultType.Created, value);
    }

    public static ApplicationResult<T> NoContent()
    {
        return new ApplicationResult<T>(ResultType.NoContent);
    }

    public static ApplicationResult<T> ValidationError(string error)
    {
        return new ApplicationResult<T>(ResultType.ValidationError, Error: error);
    }

    public static ApplicationResult<T> Unauthorized(string? error = null)
    {
        return new ApplicationResult<T>(ResultType.Unauthorized, Error: error);
    }

    public static ApplicationResult<T> Forbidden(string? error = null)
    {
        return new ApplicationResult<T>(ResultType.Forbidden, Error: error);
    }

    public static ApplicationResult<T> NotFound(string? error = null)
    {
        return new ApplicationResult<T>(ResultType.NotFound, Error: error);
    }

    public static ApplicationResult<T> Conflict(string error)
    {
        return new ApplicationResult<T>(ResultType.Conflict, Error: error);
    }

    public static ApplicationResult<T> Unavailable(string error)
    {
        return new ApplicationResult<T>(ResultType.Unavailable, Error: error);
    }

    public static ApplicationResult<T> Failure(string error)
    {
        return new ApplicationResult<T>(ResultType.Failure, Error: error);
    }
}

public sealed record ApplicationResult(ResultType ResultType, string? Error = null)
{
    public bool Succeeded => ResultType is ResultType.Success or ResultType.Created or ResultType.NoContent;

    public static ApplicationResult Success()
    {
        return new ApplicationResult(ResultType.Success);
    }

    public static ApplicationResult Created()
    {
        return new ApplicationResult(ResultType.Created);
    }

    public static ApplicationResult NoContent()
    {
        return new ApplicationResult(ResultType.NoContent);
    }

    public static ApplicationResult ValidationError(string error)
    {
        return new ApplicationResult(ResultType.ValidationError, error);
    }

    public static ApplicationResult Unauthorized(string? error = null)
    {
        return new ApplicationResult(ResultType.Unauthorized, error);
    }

    public static ApplicationResult Forbidden(string? error = null)
    {
        return new ApplicationResult(ResultType.Forbidden, error);
    }

    public static ApplicationResult NotFound(string? error = null)
    {
        return new ApplicationResult(ResultType.NotFound, error);
    }

    public static ApplicationResult Conflict(string error)
    {
        return new ApplicationResult(ResultType.Conflict, error);
    }

    public static ApplicationResult Unavailable(string error)
    {
        return new ApplicationResult(ResultType.Unavailable, error);
    }

    public static ApplicationResult Failure(string error)
    {
        return new ApplicationResult(ResultType.Failure, error);
    }
}
