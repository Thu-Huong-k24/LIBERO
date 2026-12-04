namespace LIBERO.Api.Middleware;

/// <summary>Thông báo tiếng Việt mặc định cho từng loại lỗi (BR-43, BR-44, BR-45).</summary>
public static class ApiMessages
{
    public const string ValidationFailed = "Dữ liệu không hợp lệ. Vui lòng kiểm tra lại các trường nhập liệu.";
    public const string BadRequest = "Yêu cầu không hợp lệ.";
    public const string Unauthorized = "Phiên đăng nhập không hợp lệ hoặc đã hết hạn. Vui lòng đăng nhập lại.";
    public const string Forbidden = "Bạn không có quyền thực hiện thao tác này.";
    public const string NotFound = "Không tìm thấy tài nguyên được yêu cầu.";
    public const string MethodNotAllowed = "Phương thức không được hỗ trợ.";
    public const string Conflict = "Thao tác xung đột với trạng thái hiện tại của dữ liệu.";
    public const string UnsupportedMediaType = "Định dạng dữ liệu gửi lên không được hỗ trợ.";
    public const string PayloadTooLarge = "Dữ liệu gửi lên quá lớn.";
    public const string TooManyRequests = "Bạn thao tác quá nhanh. Vui lòng thử lại sau ít phút.";
    public const string InternalError = "Hệ thống gặp sự cố. Vui lòng thử lại sau.";
    public const string Generic = "Không thể xử lý yêu cầu.";

    public const string MalformedBody = "Nội dung gửi lên không phải JSON hợp lệ.";
    public const string InvalidValue = "Giá trị không hợp lệ.";
    public const string RequiredField = "Trường {0} là bắt buộc.";

    /// <summary>Thông báo mặc định theo mã HTTP, dùng khi phản hồi lỗi không có thân.</summary>
    public static string ForStatus(int statusCode) => statusCode switch
    {
        400 => BadRequest,
        401 => Unauthorized,
        403 => Forbidden,
        404 => NotFound,
        405 => MethodNotAllowed,
        409 => Conflict,
        413 => PayloadTooLarge,
        415 => UnsupportedMediaType,
        429 => TooManyRequests,
        >= 500 => InternalError,
        _ => Generic
    };
}
