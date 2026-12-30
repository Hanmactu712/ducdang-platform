namespace DucDang.Platform.Primitives.Common;

/// <summary>
/// Railway-oriented result envelope carrying either a success value or a machine-readable failure code.
/// </summary>
/// <typeparam name="T">Type of the success payload.</typeparam>
/// <remarks>
/// Use for expected domain or validation failures instead of throwing exceptions for control flow (Constitution B8).
/// </remarks>
public sealed record Result<T>
{
    /// <summary>Indicates whether the operation succeeded.</summary>
    public bool IsSuccess { get; }

    /// <summary>Indicates whether the operation failed.</summary>
    public bool IsFailure => !IsSuccess;

    /// <summary>Success value when <see cref="IsSuccess"/> is <see langword="true"/>; otherwise default.</summary>
    public T? Value { get; }

    /// <summary>Machine-readable error code when <see cref="IsFailure"/> is <see langword="true"/>.</summary>
    public string? Error { get; }

    /// <summary>Optional structured diagnostic payload accompanying <see cref="Error"/> (never raw PII).</summary>
    public object? ErrorData { get; }

    private Result(bool isSuccess, T? value, string? error, object? errorData = null)
    {
        IsSuccess = isSuccess;
        Value = value;
        Error = error;
        ErrorData = errorData;
    }

    /// <summary>Creates a successful result containing <paramref name="value"/>.</summary>
    /// <param name="value">Result value.</param>
    /// <returns>Successful <see cref="Result{T}"/> instance.</returns>
    public static Result<T> Success(T value) => new(true, value, null);

    /// <summary>Creates a failed result carrying <paramref name="error"/>.</summary>
    /// <param name="error">Machine-readable error code.</param>
    /// <param name="errorData">Optional structured diagnostic metadata (never raw PII or secrets).</param>
    /// <returns>Failed <see cref="Result{T}"/> instance.</returns>
    public static Result<T> Failure(string error, object? errorData = null) => new(false, default, error, errorData);

    /// <summary>Transforms the success value while propagating failures unchanged.</summary>
    /// <typeparam name="TOut">Target value type.</typeparam>
    /// <param name="transform">Pure mapping function invoked only when <see cref="IsSuccess"/> is <see langword="true"/>.</param>
    /// <returns>Mapped result envelope.</returns>
    public Result<TOut> Map<TOut>(Func<T, TOut> transform)
    {
        ArgumentNullException.ThrowIfNull(transform);
        return IsSuccess ? Result<TOut>.Success(transform(Value!)) : Result<TOut>.Failure(Error!, ErrorData);
    }
}

/// <summary>
/// Non-generic railway-oriented result envelope for commands with no return payload.
/// </summary>
/// <remarks>
/// Use for expected state-dependent failures instead of throwing exceptions (Constitution B8).
/// </remarks>
public sealed record Result
{
    /// <summary>Indicates whether the operation succeeded.</summary>
    public bool IsSuccess { get; }

    /// <summary>Indicates whether the operation failed.</summary>
    public bool IsFailure => !IsSuccess;

    /// <summary>Machine-readable error code when <see cref="IsFailure"/> is <see langword="true"/>.</summary>
    public string? Error { get; }

    /// <summary>Optional structured diagnostic payload accompanying <see cref="Error"/>.</summary>
    public object? ErrorData { get; }

    private Result(bool isSuccess, string? error, object? errorData = null)
    {
        IsSuccess = isSuccess;
        Error = error;
        ErrorData = errorData;
    }

    /// <summary>Creates a successful result.</summary>
    /// <returns>Successful <see cref="Result"/> instance.</returns>
    public static Result Success() => new(true, null);

    /// <summary>Creates a failed result carrying <paramref name="error"/>.</summary>
    /// <param name="error">Machine-readable error code.</param>
    /// <param name="errorData">Optional structured diagnostic metadata.</param>
    /// <returns>Failed <see cref="Result"/> instance.</returns>
    public static Result Failure(string error, object? errorData = null) => new(false, error, errorData);
}
