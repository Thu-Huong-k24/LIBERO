using LIBERO.Controls;
using LIBERO.Models;

namespace LIBERO.ViewModels.Reader;

/// <summary>Một dòng phiếu mượn trên màn hình Độc giả: dữ liệu phiếu + các giá trị hiển thị đã tính sẵn.</summary>
public sealed class LoanRowViewModel
{
    private readonly DateTime _today;

    public LoanRowViewModel(Loan loan, DateTime now, ServiceResult? renewalCheck)
    {
        Loan = loan;
        _today = now.Date;
        DisplayStatus = loan.GetDisplayStatus(now);
        RenewalCheck = renewalCheck;
    }

    public Loan Loan { get; }

    public ServiceResult? RenewalCheck { get; }

    public LoanDisplayStatus DisplayStatus { get; }

    public string Id => Loan.Id;

    public string CopyBarcode => Loan.CopyBarcode;

    public string BookId => Loan.BookId;

    public string Title => Loan.BookTitle;

    public string BorrowerId => Loan.BorrowerId;

    public string BorrowerName => Loan.BorrowerName;

    public string Author => Loan.Book?.Author ?? string.Empty;

    public BookCoverStyle CoverStyle => Loan.Book?.CoverStyle ?? BookCoverStyle.Generic;

    public string? CoverImagePath => Loan.Book?.CoverImagePath;

    public string BorrowDateText => ReaderText.Date(Loan.BorrowDate);

    public string DueDateText => ReaderText.Date(Loan.DueDate);

    public string ReturnDateText => Loan.ReturnDate is { } date ? ReaderText.Date(date) : "—";

    public string FineText => ReaderText.Money(Loan.Fine);

    public string RenewalText => $"{Loan.RenewalCount} / {LoanPolicy.MaxRenewals}";

    public bool IsOverdue => DisplayStatus == LoanDisplayStatus.Overdue;

    public bool IsDueSoon => DisplayStatus == LoanDisplayStatus.DueSoon;

    /// <summary>Ghi chú ngắn về hạn trả, vd. "Còn 1 ngày", "Quá hạn 6 ngày".</summary>
    public string DueNote
    {
        get
        {
            var days = Loan.DaysUntilDue(_today);
            return DisplayStatus switch
            {
                LoanDisplayStatus.Overdue => $"Quá hạn {Math.Max(1, -days)} ngày",
                LoanDisplayStatus.Returned => string.Empty,
                _ => days <= 0 ? "Đến hạn hôm nay" : $"Còn {days} ngày"
            };
        }
    }

    public bool CanRenew => RenewalCheck?.Success == true;

    public string RenewTooltip => CanRenew
        ? $"Gia hạn thêm {LoanPolicy.RenewDays} ngày"
        : RenewalCheck?.Message ?? "Không thể gia hạn";

    // ---- Tab "Tiền phạt" ----

    public string FineReason
    {
        get
        {
            if (Loan.ReturnCondition == ReturnCondition.Lost)
            {
                return "Làm mất sách";
            }

            if (Loan.ReturnCondition == ReturnCondition.Damaged)
            {
                return "Làm hỏng sách";
            }

            if (Loan.ReturnDate is { } returned)
            {
                return $"Trả trễ {Math.Max(1, (returned.Date - Loan.DueDate.Date).Days)} ngày";
            }

            return $"Quá hạn {Math.Max(1, -Loan.DaysUntilDue(_today))} ngày (tạm tính)";
        }
    }

    public BadgeKind FineKind => Loan.IsFinePaid
        ? BadgeKind.Success
        : Loan.ReturnDate != null ? BadgeKind.Danger : BadgeKind.Warning;

    public string FineStatusText => Loan.IsFinePaid
        ? "Đã thanh toán"
        : Loan.ReturnDate != null ? "Chưa thu" : "Tạm tính, chưa trả sách";
}
