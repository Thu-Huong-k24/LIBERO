using System.Windows;
using System.Windows.Controls;
using LIBERO.Models;

namespace LIBERO.Controls;

/// <summary>Màu sắc ngữ nghĩa của badge / thẻ thống kê.</summary>
public enum BadgeKind
{
    Info,
    Success,
    Warning,
    Danger
}

/// <summary>Ánh xạ trạng thái nghiệp vụ sang (màu, chữ) của badge.</summary>
public static class StatusBadgeMapper
{
    public static bool TryResolve(object? status, out BadgeKind kind, out string text)
    {
        switch (status)
        {
            case StockStatus.Available: kind = BadgeKind.Success; text = "Sẵn sàng"; return true;
            case StockStatus.Limited: kind = BadgeKind.Warning; text = "Còn ít"; return true;
            case StockStatus.Unavailable: kind = BadgeKind.Danger; text = "Hết sách"; return true;
            case LoanStatus.Borrowing: kind = BadgeKind.Info; text = "Đang mượn"; return true;
            case LoanStatus.Returned: kind = BadgeKind.Success; text = "Đã trả"; return true;
            case LoanStatus.Overdue: kind = BadgeKind.Danger; text = "Quá hạn"; return true;
            case LoanDisplayStatus.Borrowing: kind = BadgeKind.Info; text = "Đang mượn"; return true;
            case LoanDisplayStatus.DueSoon: kind = BadgeKind.Warning; text = "Sắp đến hạn"; return true;
            case LoanDisplayStatus.Overdue: kind = BadgeKind.Danger; text = "Quá hạn"; return true;
            case LoanDisplayStatus.Returned: kind = BadgeKind.Success; text = "Đã trả"; return true;
            case ReservationStatus.Pending: kind = BadgeKind.Warning; text = "Chờ xác nhận"; return true;
            case ReservationStatus.Confirmed: kind = BadgeKind.Success; text = "Đã xác nhận"; return true;
            case ReservationStatus.Cancelled: kind = BadgeKind.Info; text = "Đã hủy"; return true;
            case ReservationStatus.Expired: kind = BadgeKind.Danger; text = "Hết hạn"; return true;
            case ReservationStatus.Rejected: kind = BadgeKind.Danger; text = "Đã từ chối"; return true;
            case ReservationStatus.Completed: kind = BadgeKind.Success; text = "Đã nhận sách"; return true;
            case CopyStatus.Available: kind = BadgeKind.Success; text = "Khả dụng"; return true;
            case CopyStatus.Borrowed: kind = BadgeKind.Info; text = "Đang mượn"; return true;
            case CopyStatus.Reserved: kind = BadgeKind.Warning; text = "Đang giữ"; return true;
            case CopyStatus.Unavailable: kind = BadgeKind.Danger; text = "Không khả dụng"; return true;
            case AccountStatus.Active: kind = BadgeKind.Success; text = "Hoạt động"; return true;
            case AccountStatus.Locked: kind = BadgeKind.Danger; text = "Đã khóa"; return true;
            default: kind = BadgeKind.Info; text = string.Empty; return false;
        }
    }
}

/// <summary>
/// Badge dạng viên thuốc hiển thị trạng thái. Hai cách dùng:
/// 1) Tự động: &lt;controls:StatusBadge Status="{Binding StockStatus}" /&gt; (StockStatus, LoanStatus, AccountStatus);
/// 2) Thủ công: &lt;controls:StatusBadge Kind="Warning" Text="Cảnh báo" /&gt;.
/// Giao diện: Resources/Styles/DataControls.xaml.
/// </summary>
public class StatusBadge : Control
{
    public static readonly DependencyProperty KindProperty = DependencyProperty.Register(
        nameof(Kind), typeof(BadgeKind), typeof(StatusBadge), new PropertyMetadata(BadgeKind.Info));

    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(StatusBadge), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty StatusProperty = DependencyProperty.Register(
        nameof(Status), typeof(object), typeof(StatusBadge), new PropertyMetadata(null, OnStatusChanged));

    static StatusBadge()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(StatusBadge), new FrameworkPropertyMetadata(typeof(StatusBadge)));
    }

    public BadgeKind Kind
    {
        get => (BadgeKind)GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    public string Text
    {
        get => (string?)GetValue(TextProperty) ?? string.Empty;
        set => SetValue(TextProperty, value);
    }

    /// <summary>Trạng thái nghiệp vụ (enum) tự quyết định màu và chữ.</summary>
    public object? Status
    {
        get => GetValue(StatusProperty);
        set => SetValue(StatusProperty, value);
    }

    private static void OnStatusChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (StatusBadgeMapper.TryResolve(e.NewValue, out var kind, out var text))
        {
            d.SetCurrentValue(KindProperty, kind);
            d.SetCurrentValue(TextProperty, text);
        }
    }
}
