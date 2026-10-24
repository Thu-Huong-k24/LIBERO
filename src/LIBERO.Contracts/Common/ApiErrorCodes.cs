namespace LIBERO.Contracts.Common;

/// <summary>
/// Mã lỗi máy đọc được cho <see cref="ApiError.Code"/>. ĐỀ XUẤT: tài liệu (BR-41..BR-45) chỉ quy định mã HTTP
/// và "lý do cụ thể" bằng chữ; danh sách mã dưới đây chỉ gom các lý do đã được nêu trong BR/UC để
/// FE phân biệt được lỗi 409. Chờ xác nhận trước khi BE coi là chính thức.
/// Lỗi 401/403/404/400 chỉ cần mã HTTP; <see cref="ValidationFailed"/> đi kèm <see cref="ApiError.FieldErrors"/>.
/// </summary>
public static class ApiErrorCodes
{
    // 400 — BR-45
    public const string ValidationFailed = "VALIDATION_FAILED";

    // 401 / 403 — UC-01, BR-28, BR-29
    public const string InvalidCredentials = "INVALID_CREDENTIALS";
    public const string AccountLocked = "ACCOUNT_LOCKED";

    // 409 — tài khoản (BR-26, BR-30, BR-31)
    public const string DuplicateEmail = "DUPLICATE_EMAIL";
    public const string DuplicateIdentityNumber = "DUPLICATE_IDENTITY_NUMBER";
    public const string CannotLockSelf = "CANNOT_LOCK_SELF";
    public const string InvalidOtp = "INVALID_OTP";
    public const string WrongCurrentPassword = "WRONG_CURRENT_PASSWORD";

    // 409 — điều kiện mượn / đặt giữ (BR-01, BR-05, BR-07, BR-12, BR-15, BR-39)
    public const string ReaderHasUnpaidFines = "READER_HAS_UNPAID_FINES";
    public const string ReaderHasOverdueLoans = "READER_HAS_OVERDUE_LOANS";
    public const string LoanLimitExceeded = "LOAN_LIMIT_EXCEEDED";
    public const string BookUnavailable = "BOOK_UNAVAILABLE";
    public const string CopyNotAvailable = "COPY_NOT_AVAILABLE";
    public const string DuplicateReservation = "DUPLICATE_RESERVATION";
    public const string ConcurrencyConflict = "CONCURRENCY_CONFLICT";

    // 409 — gia hạn, đặt giữ (BR-03, BR-04, BR-14)
    public const string RenewalLimitReached = "RENEWAL_LIMIT_REACHED";
    public const string LoanOverdue = "LOAN_OVERDUE";
    public const string BookReservedByOthers = "BOOK_RESERVED_BY_OTHERS";
    public const string ReservationNotActionable = "RESERVATION_NOT_ACTIONABLE";

    // 409 — trả sách / thu phạt (BR-16, BR-38)
    public const string LoanAlreadyReturned = "LOAN_ALREADY_RETURNED";
    public const string FineAlreadyPaid = "FINE_ALREADY_PAID";

    // 502 — thử gửi email SMTP thất bại (UC-15 [E2])
    public const string SmtpTestFailed = "SMTP_TEST_FAILED";

    // 409 — sách, đánh giá (BR-10, BR-20)
    public const string DuplicateIsbn = "DUPLICATE_ISBN";
    public const string DuplicateBarcode = "DUPLICATE_BARCODE";
    public const string ReviewNotAllowed = "REVIEW_NOT_ALLOWED";
}
