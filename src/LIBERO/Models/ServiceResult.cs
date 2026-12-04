namespace LIBERO.Models;

/// <summary>Kết quả một thao tác nghiệp vụ của dịch vụ: thành công, hoặc thất bại kèm lý do hiển thị cho người dùng.</summary>
public record ServiceResult(bool Success, string? Message = null)
{
    /// <summary>Mã lỗi của máy chủ (<c>ApiErrorCodes</c>) khi dịch vụ gọi API; null với mock hoặc thành công.</summary>
    public string? ErrorCode { get; init; }

    /// <summary>Lỗi theo từng trường nhập liệu (400): tên trường như DTO (PascalCase) → thông báo. Form hiển thị cạnh ô nhập.</summary>
    public IReadOnlyDictionary<string, string[]>? FieldErrors { get; init; }

    public static ServiceResult Ok(string? message = null) => new(true, message);

    public static ServiceResult Fail(string message) => new(false, message);
}

/// <summary>Kết quả kèm giá trị (vd. đơn đặt giữ vừa tạo).</summary>
public sealed record ServiceResult<T>(bool Success, T? Value, string? Message = null)
    : ServiceResult(Success, Message)
{
    public static ServiceResult<T> Ok(T value, string? message = null) => new(true, value, message);

    public static new ServiceResult<T> Fail(string message) => new(false, default, message);
}

/// <summary>
/// Lỗi tải dữ liệu do dịch vụ báo qua <see cref="ServiceResult{T}"/> (mất mạng, 500, 403…). Trang kế thừa
/// AsyncPageViewModelBase để nó rơi vào trạng thái lỗi kèm nút "Thử lại", thay vì hiện danh sách rỗng như thể không có dữ liệu.
/// </summary>
public sealed class ServiceFailureException(string message, string? errorCode = null) : Exception(message)
{
    public string? ErrorCode { get; } = errorCode;
}

public static class ServiceResultExtensions
{
    /// <summary>
    /// Lấy giá trị của một thao tác ĐỌC; thất bại thì ném <see cref="ServiceFailureException"/> mang thông báo của dịch vụ.
    /// Thành công với giá trị null là "không tìm thấy" (hợp lệ), khác với thất bại.
    /// </summary>
    public static T ValueOrThrow<T>(this ServiceResult<T> result)
        => result.Success
            ? result.Value!
            : throw new ServiceFailureException(result.Message ?? "Không tải được dữ liệu.", result.ErrorCode);
}
