using LIBERO.Models;

namespace LIBERO.ViewModels.Reader;

/// <summary>Một dòng đơn đặt giữ trên màn hình Độc giả.</summary>
public sealed class ReservationRowViewModel
{
    public ReservationRowViewModel(Reservation reservation, DateTime now)
    {
        Reservation = reservation;
        var remaining = reservation.ExpiresAt - now;
        RemainingText = reservation.IsActive ? ReaderText.Remaining(remaining) : "—";
        IsExpiringSoon = reservation.IsActive && remaining <= TimeSpan.FromHours(LoanPolicy.ReservationExpiringHours);
    }

    public Reservation Reservation { get; }

    public string Id => Reservation.Id;

    public string UserName => Reservation.UserName;

    /// <summary>Thủ thư có thể xác nhận/từ chối khi đơn còn chờ xác nhận.</summary>
    public bool CanProcess => Reservation.Status == ReservationStatus.Pending;

    public Book Book => Reservation.Book;

    public string Title => Reservation.Book.Title;

    public string Author => Reservation.Book.Author;

    public BookCoverStyle CoverStyle => Reservation.Book.CoverStyle;

    public string? CoverImagePath => Reservation.Book.CoverImagePath;

    public ReservationStatus Status => Reservation.Status;

    public string RequestedAtText => ReaderText.DateTimeText(Reservation.RequestedAt);

    public string ExpiresAtText => ReaderText.DateTimeText(Reservation.ExpiresAt);

    public string RemainingText { get; }

    /// <summary>Còn không quá 12 giờ (BR-11): hiển thị cảnh báo.</summary>
    public bool IsExpiringSoon { get; }

    public bool CanCancel => Reservation.IsActive;
}
