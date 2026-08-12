using System.Diagnostics.CodeAnalysis;

namespace GameLister.Core.Results;

/// <summary>
/// An operation outcome that is either success or a failure carrying a non-empty reason.
/// </summary>
/// <remarks>
/// This type exists to make a specific v2.1 bug unwritable. The old code used
/// <c>out string badResponse</c>, set it to <see cref="string.Empty"/> on success, and
/// every one of the six call sites tested <c>badResponse is not null</c> — always true.
/// Success and failure shared a representation, so every successful operation reported
/// an error and cleared the console. Here a failure cannot carry an empty reason and
/// success cannot carry one at all.
/// </remarks>
public readonly record struct Result
{
    public bool IsSuccess { get; }

    public string? Error { get; }

    private Result(bool isSuccess, string? error)
    {
        IsSuccess = isSuccess;
        Error = error;
    }

    public static Result Success() => new(true, null);

    public static Result Failure(string error)
    {
        if (string.IsNullOrWhiteSpace(error))
            throw new ArgumentException("A failure must carry a non-empty error.", nameof(error));

        return new Result(false, error);
    }
}

/// <inheritdoc cref="Result"/>
/// <typeparam name="T">The value produced on success.</typeparam>
[SuppressMessage(
    "Design",
    "CA1000:Do not declare static members on generic types",
    Justification =
        "Result<T>.Success/Failure is the established factory idiom for result types. " +
        "The CA1000-compliant alternative moves construction into a separate helper " +
        "class, which reads worse at every call site and buys nothing here: the type " +
        "argument is almost always already written in the return type.")]
public readonly record struct Result<T>
{
    private readonly T? _value;

    public bool IsSuccess { get; }

    public string? Error { get; }

    /// <summary>The success value. Throws when the result is a failure.</summary>
    public T Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException($"Cannot read Value of a failed result: {Error}");

    private Result(bool isSuccess, T? value, string? error)
    {
        IsSuccess = isSuccess;
        _value = value;
        Error = error;
    }

    public static Result<T> Success(T value) => new(true, value, null);

    public static Result<T> Failure(string error)
    {
        if (string.IsNullOrWhiteSpace(error))
            throw new ArgumentException("A failure must carry a non-empty error.", nameof(error));

        return new Result<T>(false, default, error);
    }
}
