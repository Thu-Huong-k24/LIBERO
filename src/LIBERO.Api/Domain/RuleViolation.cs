namespace LIBERO.Api.Domain;

/// <summary>
/// Loại vi phạm quy tắc, độc lập với HTTP. Tầng API đổi sang 404/403/409 (BR-43, BR-42, BR-44).
/// Cùng một mã (vd. <c>ACCOUNT_LOCKED</c>) có thể là 403 ở đặt giữ nhưng 409 ở kiểm tra điều kiện mượn
/// (CONTRACT_MAPPING #21 và D-04), nên loại do từng quy tắc chọn, không suy ra từ mã.
/// </summary>
public enum ViolationKind
{
    NotFound,
    Forbidden,
    Conflict
}

/// <param name="Code">Hằng trong <c>ApiErrorCodes</c>; null với NotFound/Forbidden thông thường.</param>
/// <param name="Message">Thông báo tiếng Việt cho người dùng (BR-43, BR-44).</param>
public sealed record RuleViolation(ViolationKind Kind, string? Code, string Message);

/// <summary>Kết quả của một thao tác nghiệp vụ: thành công hoặc một <see cref="RuleViolation"/>. Không dùng ngoại lệ cho luồng nghiệp vụ.</summary>
public class Result
{
    public RuleViolation? Violation { get; }

    public bool IsSuccess => Violation is null;

    protected Result(RuleViolation? violation) => Violation = violation;

    public static Result Ok() => new(null);

    public static Result Fail(RuleViolation violation) => new(violation);

    public static implicit operator Result(RuleViolation violation) => Fail(violation);
}

public sealed class Result<T> : Result
{
    private readonly T? _value;

    /// <summary>Chỉ dùng khi <see cref="Result.IsSuccess"/>; ngược lại ném <see cref="InvalidOperationException"/>.</summary>
    public T Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException("Không có giá trị vì thao tác vi phạm quy tắc: " + Violation!.Code);

    private Result(T? value, RuleViolation? violation) : base(violation) => _value = value;

    public static Result<T> Ok(T value) => new(value, null);

    public new static Result<T> Fail(RuleViolation violation) => new(default, violation);

    public static implicit operator Result<T>(RuleViolation violation) => Fail(violation);

    public static implicit operator Result<T>(T value) => Ok(value);
}
