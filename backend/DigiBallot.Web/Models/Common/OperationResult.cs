namespace DigiBallot.Web.Models.Common;

/// <summary>
/// Outcome of a service call that can fail for an expected reason (for example "email already used").
/// Exceptions are kept for real bugs.
/// </summary>
public class OperationResult
{
    protected OperationResult(bool succeeded, string message)
    {
        Succeeded = succeeded;
        Message = message;
    }

    public bool Succeeded { get; }

    public string Message { get; }

    public static OperationResult Ok(string message = "") => new(true, message);

    public static OperationResult Fail(string message) => new(false, message);
}

/// <summary>An <see cref="OperationResult"/> that also carries a value when it succeeds.</summary>
public sealed class OperationResult<T> : OperationResult
{
    private OperationResult(bool succeeded, string message, T? value) : base(succeeded, message)
    {
        Value = value;
    }

    public T? Value { get; }

    public static OperationResult<T> Ok(T value, string message = "") => new(true, message, value);

    public static new OperationResult<T> Fail(string message) => new(false, message, default);
}
