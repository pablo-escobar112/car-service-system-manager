using CarService.Contracts;

namespace CarService.Modules.Common;

public class OperationResult
{
    protected OperationResult(ApiErrorDto? error)
    {
        Error = error;
    }

    public ApiErrorDto? Error { get; }

    public bool IsSuccess => Error is null;

    public static OperationResult Ok() => new(null);

    public static OperationResult Fail(string code, string message) => new(new ApiErrorDto(code, message));
}

public sealed class OperationResult<T> : OperationResult
{
    private OperationResult(T? value, ApiErrorDto? error) : base(error)
    {
        Value = value;
    }

    public T? Value { get; }

    public static OperationResult<T> Ok(T value) => new(value, null);

    public new static OperationResult<T> Fail(string code, string message) => new(default, new ApiErrorDto(code, message));
}
