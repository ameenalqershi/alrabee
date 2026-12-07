namespace AlRabee.Domain.Common;

/// <summary>An explicit outcome for expected business failures, never an exception wrapper.</summary>
public sealed class Result<T> where T : notnull
{
    private readonly T? _value;
    private readonly Error? _error;

    private Result(T value)
    {
        ArgumentNullException.ThrowIfNull(value);
        _value = value;
        IsSuccess = true;
    }

    private Result(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        _error = error;
    }

    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public T Value => IsSuccess ? _value! : throw new InvalidOperationException("A failure has no value.");
    public Error Error => IsFailure ? _error! : throw new InvalidOperationException("A success has no error.");

    public static Result<T> Success(T value) => new(value);
    public static Result<T> Failure(Error error) => new(error);
}
