namespace RpgForge.Domain.Common;

public readonly record struct Result
{
    public bool IsSuccess { get; }
    public AppError? Error { get; }

    private Result(bool isSuccess, AppError? error)
    {
        IsSuccess = isSuccess;
        Error = error;
    }

    public static Result Success() => new(true, null);

    public static Result Failure(AppError error) => new(false, error ?? throw new ArgumentNullException(nameof(error)));

    public static Result Failure(ErrorCode code, string? contextKey = null, IReadOnlyDictionary<string, string>? parameters = null) =>
        new(false, new AppError(code, contextKey, parameters));
}

public readonly record struct Result<T>
{
    public bool IsSuccess { get; }
    public T? Value { get; }
    public AppError? Error { get; }

    private Result(bool isSuccess, T? value, AppError? error)
    {
        IsSuccess = isSuccess;
        Value = value;
        Error = error;
    }

    public static Result<T> Success(T value) => new(true, value, null);

    public static Result<T> Failure(AppError error) => new(false, default, error ?? throw new ArgumentNullException(nameof(error)));

    public static Result<T> Failure(ErrorCode code, string? contextKey = null, IReadOnlyDictionary<string, string>? parameters = null) =>
        new(false, default, new AppError(code, contextKey, parameters));
}
