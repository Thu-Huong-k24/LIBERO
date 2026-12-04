namespace LIBERO.Services.Api;

/// <summary>Loại lỗi gọi API mà giao diện cần phân biệt (CLAUDE.md §5). Không phụ thuộc kiểu số mã HTTP.</summary>
public enum ApiFailureKind
{
    /// <summary>401: thiếu/sai/hết hạn token (hoặc tài khoản không còn).</summary>
    Unauthorized,

    /// <summary>403 kèm <c>ACCOUNT_LOCKED</c>.</summary>
    AccountLocked,

    /// <summary>403 khác: không đủ quyền.</summary>
    Forbidden,

    /// <summary>400: dữ liệu không hợp lệ, có thể kèm <see cref="ApiFailure.FieldErrors"/>.</summary>
    Validation,

    NotFound,

    /// <summary>409: vi phạm quy tắc nghiệp vụ; phân nhánh theo <see cref="ApiFailure.Code"/>.</summary>
    Conflict,

    /// <summary>5xx.</summary>
    Server,

    /// <summary>Không tới được máy chủ hoặc quá thời gian chờ.</summary>
    Network,

    /// <summary>Phản hồi ngoài dự kiến (mã lạ, thân không đọc được).</summary>
    Unexpected
}

/// <param name="Status">Mã HTTP; 0 khi không có phản hồi (mất mạng, quá hạn).</param>
/// <param name="Message">Thông báo tiếng Việt hiển thị cho người dùng (từ <c>ApiError.Message</c> nếu có).</param>
/// <param name="Code">Mã trong <c>ApiErrorCodes</c> nếu máy chủ trả.</param>
/// <param name="FieldErrors">Tên trường (PascalCase như DTO) → thông báo, cho lỗi 400.</param>
public sealed record ApiFailure(
    ApiFailureKind Kind,
    int Status,
    string Message,
    string? Code = null,
    IReadOnlyDictionary<string, string[]>? FieldErrors = null)
{
    public const string NetworkMessage = "Không kết nối được tới máy chủ. Vui lòng kiểm tra mạng rồi thử lại.";
    public const string TimeoutMessage = "Máy chủ phản hồi quá lâu. Vui lòng thử lại.";
    public const string ServerMessage = "Hệ thống gặp sự cố. Vui lòng thử lại sau.";
    public const string UnexpectedMessage = "Không xử lý được phản hồi từ máy chủ.";
}
