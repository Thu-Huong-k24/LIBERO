using LIBERO.Models;
using LIBERO.Services.Session;
using LIBERO.Services.Toasts;
using LIBERO.Contracts.Common;

namespace LIBERO.Services.Api;

/// <summary>Xử lý lỗi dùng chung của mọi lệnh gọi API (CLAUDE.md §5). <see cref="ApiClient"/> gọi nó cho mỗi lỗi.</summary>
public interface IApiFailureHandler
{
    void Handle(ApiFailure failure);
}

/// <summary>
/// Quy tắc dùng chung ở phía giao diện (menu/nút ẩn theo vai trò chỉ là tiện ích, server mới là hàng rào):
/// <list type="bullet">
/// <item>401 khi đang đăng nhập: báo phiên hết hạn, xóa token, kết thúc phiên (giao diện về màn đăng nhập).</item>
/// <item>403 <c>ACCOUNT_LOCKED</c> khi đang đăng nhập: báo thông báo của server rồi đăng xuất.</item>
/// <item>400: <c>FieldErrors</c> do form hiển thị cạnh ô nhập (qua <c>ServiceResult.FieldErrors</c>); chỉ toast khi không có trường nào.</item>
/// <item>409: toast theo <c>Code</c>. Các lỗi còn lại: toast thông báo của server.</item>
/// </list>
/// 401/403-khóa khi <b>chưa</b> đăng nhập là lỗi của chính màn đăng nhập (sai mật khẩu, tài khoản khóa), nên không toast
/// và không đăng xuất: form đăng nhập tự hiển thị <c>ServiceResult.Message</c>.
/// </summary>
public sealed class UiApiFailureHandler(ISessionContext session, IToastService toasts, ITokenStore tokens) : IApiFailureHandler
{
    public void Handle(ApiFailure failure)
    {
        switch (failure.Kind)
        {
            case ApiFailureKind.Unauthorized:
                if (session.IsSignedIn)
                    EndSession(failure.Message, ToastKind.Warning, "Phiên đăng nhập hết hạn");
                break;

            case ApiFailureKind.AccountLocked:
                if (session.IsSignedIn)
                    EndSession(failure.Message, ToastKind.Danger, "Tài khoản bị khóa");
                break;

            case ApiFailureKind.Forbidden:
                toasts.Show(failure.Message, ToastKind.Danger, "Không đủ quyền");
                break;

            case ApiFailureKind.Validation:
                if (failure.FieldErrors is not { Count: > 0 })
                    toasts.Show(failure.Message, ToastKind.Warning, "Dữ liệu không hợp lệ");
                break;

            case ApiFailureKind.NotFound:
                toasts.Show(failure.Message, ToastKind.Warning, "Không tìm thấy");
                break;

            case ApiFailureKind.Conflict:
                toasts.Show(failure.Message, ToastKind.Warning, ConflictTitles.For(failure.Code));
                break;

            default: // Server, Network, Unexpected
                toasts.Show(failure.Message, ToastKind.Danger, "Lỗi hệ thống");
                break;
        }
    }

    // Thông báo trước rồi mới đăng xuất, để người dùng thấy lý do.
    private void EndSession(string message, ToastKind kind, string title)
    {
        toasts.Show(message, kind, title);
        tokens.Clear();
        session.SignOut();
    }
}

/// <summary>Tiêu đề toast cho lỗi 409 theo <see cref="ApiErrorCodes"/>; mã lạ dùng tiêu đề chung.</summary>
public static class ConflictTitles
{
    public const string Default = "Không thực hiện được";

    private static readonly Dictionary<string, string> Titles = new()
    {
        [ApiErrorCodes.ConcurrencyConflict] = "Có người vừa thao tác trước bạn",
        [ApiErrorCodes.BookUnavailable] = "Sách đã hết",
        [ApiErrorCodes.CopyNotAvailable] = "Bản sao không sẵn sàng",
        [ApiErrorCodes.DuplicateReservation] = "Đã đặt giữ sách này",
        [ApiErrorCodes.ReaderHasUnpaidFines] = "Còn nợ phạt",
        [ApiErrorCodes.ReaderHasOverdueLoans] = "Còn sách quá hạn",
        [ApiErrorCodes.LoanLimitExceeded] = "Vượt hạn mức mượn",
        [ApiErrorCodes.RenewalLimitReached] = "Hết lượt gia hạn",
        [ApiErrorCodes.LoanOverdue] = "Phiếu đã quá hạn",
        [ApiErrorCodes.BookReservedByOthers] = "Sách đã có người đặt",
        [ApiErrorCodes.ReservationNotActionable] = "Đơn không còn xử lý được",
        [ApiErrorCodes.LoanAlreadyReturned] = "Phiếu đã được trả",
        [ApiErrorCodes.FineAlreadyPaid] = "Khoản phạt đã thu",
        [ApiErrorCodes.DuplicateEmail] = "Email đã được dùng",
        [ApiErrorCodes.DuplicateIdentityNumber] = "Số định danh đã được dùng",
        [ApiErrorCodes.DuplicateIsbn] = "ISBN đã tồn tại",
        [ApiErrorCodes.DuplicateBarcode] = "Mã vạch đã tồn tại",
        [ApiErrorCodes.CannotLockSelf] = "Không thể tự khóa",
        [ApiErrorCodes.InvalidOtp] = "Mã OTP không đúng",
        [ApiErrorCodes.WrongCurrentPassword] = "Sai mật khẩu hiện tại",
        [ApiErrorCodes.ReviewNotAllowed] = "Chưa thể đánh giá"
    };

    public static string For(string? code) => code is not null && Titles.TryGetValue(code, out var title) ? title : Default;
}
