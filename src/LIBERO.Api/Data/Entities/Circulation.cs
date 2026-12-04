using LIBERO.Contracts.Loans;
using LIBERO.Contracts.Notifications;
using LIBERO.Contracts.Reservations;

namespace LIBERO.Api.Data.Entities;

/// <summary>Bảng <c>reservations</c>. Đơn Pending/Confirmed luôn giữ một bản sao cụ thể (BR-04).</summary>
public class Reservation
{
    public long ReservationId { get; set; }

    /// <summary>Để trống = DB sinh <c>RS-{reservation_code_seq}</c>.</summary>
    public string ReservationCode { get; set; } = null!;

    public long UserId { get; set; }
    public long BookId { get; set; }
    public long? BookCopyId { get; set; }

    /// <summary>Để trống = DB gán <c>CURRENT_TIMESTAMP</c>.</summary>
    public DateTimeOffset ReservedAt { get; set; }

    /// <summary>ReservedAt + ReserveHours, chốt lúc đặt (BR-04, BR-35).</summary>
    public DateTimeOffset ExpirationDate { get; set; }

    public ReservationStatus Status { get; set; } = ReservationStatus.Pending;
    public long? ConfirmedBy { get; set; }
    public DateTimeOffset? ConfirmedAt { get; set; }

    /// <summary>Có giá trị khi đơn đã đóng (mọi trạng thái trừ Pending/Confirmed).</summary>
    public DateTimeOffset? ClosedAt { get; set; }

    public string? RejectionReason { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public User? User { get; set; }
    public Book? Book { get; set; }
    public BookCopy? BookCopy { get; set; }
}

/// <summary>Bảng <c>loans</c> (phiếu mượn). Tối đa một phiếu đang mở cho mỗi bản sao (BR-38, BR-39).</summary>
public class Loan
{
    public long LoanId { get; set; }

    /// <summary>Để trống = DB sinh <c>TX-{loan_code_seq}</c>.</summary>
    public string LoanCode { get; set; } = null!;

    public long UserId { get; set; }
    public long BookCopyId { get; set; }
    public long? LibrarianId { get; set; }

    /// <summary>
    /// Đơn đặt giữ đã hoàn tất thành phiếu này (BR-13, D-03). Ràng buộc composite
    /// <c>fk_loans_reservation_match</c> buộc cùng độc giả và cùng bản sao với đơn; nó chỉ có trong migration
    /// vì EF không mô hình hóa được khóa ngoại tham chiếu cột nullable.
    /// </summary>
    public long? ReservationId { get; set; }

    public DateTimeOffset BorrowDate { get; set; }
    public DateTimeOffset DueDate { get; set; }
    public DateTimeOffset? ReturnDate { get; set; }
    public ReturnCondition? ReturnCondition { get; set; }
    public short RenewCount { get; set; }
    public LoanStatus Status { get; set; } = LoanStatus.Borrowed;
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public User? User { get; set; }
    public BookCopy? BookCopy { get; set; }
}

/// <summary>Bảng <c>fines</c>. Mỗi phiếu có tối đa một khoản phạt mỗi loại (chống thu trùng).</summary>
public class Fine
{
    public long FineId { get; set; }
    public long LoanId { get; set; }
    public FineType FineType { get; set; }
    public int OverdueDays { get; set; }
    public decimal Amount { get; set; }
    public required string Reason { get; set; }
    public FineStatus Status { get; set; } = FineStatus.Unpaid;
    public DateTimeOffset AssessedAt { get; set; }
    public DateTimeOffset? PaidAt { get; set; }
    public long? CollectedBy { get; set; }

    /// <summary>Hiện chỉ có <c>Cash</c> (CHECK ở DB).</summary>
    public string? PaymentMethod { get; set; }

    public Loan? Loan { get; set; }
}

/// <summary>Bảng <c>reviews</c> (một đánh giá mỗi độc giả mỗi đầu sách).</summary>
public class Review
{
    public long ReviewId { get; set; }
    public long UserId { get; set; }
    public long BookId { get; set; }
    public short Rating { get; set; }
    public required string Comment { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Bảng <c>wishlists</c> (khóa chính kép UserId + BookId).</summary>
public class Wishlist
{
    public long UserId { get; set; }
    public long BookId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>Bảng <c>notifications</c>. <c>Target*</c> khớp <c>NotificationDto</c> (D-17).</summary>
public class Notification
{
    public long NotificationId { get; set; }
    public long UserId { get; set; }
    public NotificationType NotificationType { get; set; }
    public required string Title { get; set; }
    public required string Message { get; set; }
    public string? TargetScreen { get; set; }
    public string? TargetTab { get; set; }
    public string? TargetRefId { get; set; }
    public bool IsImportant { get; set; }
    public bool IsRead { get; set; }
    public DateTimeOffset? ReadAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
