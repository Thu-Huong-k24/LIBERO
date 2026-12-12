using LIBERO.Controls;
using LIBERO.Models;

namespace LIBERO.ViewModels.Reader;

/// <summary>Một dòng khoản phạt trong tab "Tiền phạt" của màn Sách đang mượn.</summary>
public sealed class FineRowViewModel
{
    public FineRowViewModel(FineItem item)
    {
        Item = item;
    }

    public FineItem Item { get; }

    public string Id => string.IsNullOrWhiteSpace(Item.LoanCode) ? Item.LoanId : Item.LoanCode;

    public string BookId => Item.BookId;

    public string Title => Item.BookTitle;

    public string Author => Item.Book?.Author ?? string.Empty;

    public BookCoverStyle CoverStyle => Item.Book?.CoverStyle ?? BookCoverStyle.Generic;

    public string? CoverImagePath => Item.Book?.CoverImagePath;

    public string FineReason => Item.Reason;

    public decimal Amount => Item.Amount;

    public bool IsPaid => Item.IsPaid;

    public string FineText => ReaderText.Money(Item.Amount);

    public BadgeKind FineKind => Item.IsPaid
        ? BadgeKind.Success
        : Item.IsProvisional ? BadgeKind.Warning : BadgeKind.Danger;

    public string FineStatusText => Item.IsPaid
        ? "Đã thanh toán"
        : Item.IsProvisional ? "Tạm tính, chưa trả sách" : "Chưa thu";
}
