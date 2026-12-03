using LIBERO.Controls;
using LIBERO.Models;
using LIBERO.ViewModels.Reader;

namespace LIBERO.ViewModels.Admin;

/// <summary>Một dòng nhật ký kiểm toán đã định dạng để hiển thị (chỉ đọc).</summary>
public sealed class AuditRowViewModel
{
    public AuditRowViewModel(AuditLogEntry entry)
    {
        Entry = entry;
    }

    public AuditLogEntry Entry { get; }

    public string TimeText => ReaderText.DateTimeText(Entry.Time);

    public string ShortTimeText => Entry.Time.ToString("dd/MM HH:mm");

    public string Actor => $"{Entry.ActorId} · {Entry.ActorName}";

    public string ActorId => Entry.ActorId;

    public string Action => Entry.Action;

    public string Target => Entry.Target;

    public string Detail => Entry.Detail;

    public string CategoryText => CategoryName(Entry.Category);

    public BadgeKind ResultKind => Entry.Success ? BadgeKind.Success : BadgeKind.Danger;

    public string ResultText => Entry.Success ? "Thành công" : "Thất bại";

    public static string CategoryName(AuditCategory category) => category switch
    {
        AuditCategory.Account => "Tài khoản",
        AuditCategory.Config => "Cấu hình",
        AuditCategory.Borrowing => "Mượn trả & phạt",
        AuditCategory.Inventory => "Kho sách",
        AuditCategory.Reservation => "Đặt giữ",
        _ => "Bảo mật"
    };
}
