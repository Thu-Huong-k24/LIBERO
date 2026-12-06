using LIBERO.Contracts.Books;
using LIBERO.Contracts.Reservations;
using LIBERO.Contracts.Users;

namespace LIBERO.Api.Persistence;

// Bản ghi tối thiểu mà logic đặt giữ và mượn/trả cần, dùng chung cho mọi repository của lưu thông (đặt giữ, mượn, sau này trả
// và job). Phần DB ánh xạ các lớp này từ entity EF; không dùng entity EF trực tiếp để logic chạy được trên repository giả
// mà không cần DbContext. Nằm ngoài namespace của từng tính năng để Loans không phụ thuộc vào Reservations.

public sealed class ReaderRecord
{
    public required int UserId { get; init; }

    /// <summary>Mã thẻ độc giả (BR-26). Chỉ mượn sách (BE-302) cần; đặt giữ định danh theo <see cref="UserId"/> lấy từ JWT.</summary>
    public string UserCode { get; init; } = string.Empty;

    public string FullName { get; init; } = string.Empty;

    public string Email { get; init; } = string.Empty;

    public required UserStatus Status { get; set; }

    /// <summary>Tổng nợ phạt chưa thu (BR-05).</summary>
    public decimal UnpaidFineAmount { get; set; }
}

public sealed class BookRecord
{
    public required int BookId { get; init; }
    public string Title { get; init; } = string.Empty;
    public decimal Price { get; set; }
    public bool IsActive { get; set; } = true;
    public required int TotalCopies { get; set; }

    /// <summary>BR-09, BR-40: 0 ≤ AvailableCopies ≤ TotalCopies.</summary>
    public required int AvailableCopies { get; set; }
}

public sealed class CopyRecord
{
    public required int BookCopyId { get; init; }
    public required int BookId { get; init; }
    public required string Barcode { get; init; }
    public CopyStatus Status { get; set; } = CopyStatus.Available;
    public CopyCondition Condition { get; set; } = CopyCondition.Good;
}

public sealed class ReservationRecord
{
    public int ReservationId { get; set; }

    /// <summary>Mã hiển thị RS-xxxx.</summary>
    public required string Code { get; init; }

    public required int ReaderId { get; init; }
    public required int BookId { get; init; }
    public required int BookCopyId { get; init; }
    public required ReservationStatus Status { get; set; }
    public required DateTimeOffset ReservedAt { get; init; }

    /// <summary>BR-04: ReservedAt + ReserveHours (chốt theo ReserveHours lúc đặt, BR-35 không hồi tố).</summary>
    public required DateTimeOffset ExpiresAt { get; init; }

    public int? ConfirmedBy { get; set; }

    public DateTimeOffset? ProcessedAt { get; set; }
}
