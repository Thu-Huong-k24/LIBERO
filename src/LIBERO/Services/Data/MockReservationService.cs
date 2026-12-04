using LIBERO.Data.Mock;
using LIBERO.Helpers;
using LIBERO.Models;

namespace LIBERO.Services.Data;

public sealed class MockReservationService : IReservationService
{
    private static readonly TimeSpan Latency = TimeSpan.FromMilliseconds(200);
    private static int _nextNumber = 1043;

    public async Task<ServiceResult<IReadOnlyList<Reservation>>> GetReservationsAsync(string userId, ReservationQuery query, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        ExpireOverdueReservations();

        return ServiceResult<IReadOnlyList<Reservation>>.Ok(MockDataSeed.Reservations
            .Where(r => r.UserId == userId)
            .Where(r => TextSearch.MatchesAny(query.Keyword, r.Id, r.Book.Title, r.Book.Author))
            .OrderByDescending(r => r.RequestedAt)
            .ToList());
    }

    public async Task<ServiceResult<IReadOnlyList<Reservation>>> GetAllReservationsAsync(ReservationQuery query, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        ExpireOverdueReservations();

        return ServiceResult<IReadOnlyList<Reservation>>.Ok(MockDataSeed.Reservations
            .Where(r => TextSearch.MatchesAny(query.Keyword, r.Id, r.Book.Title, r.Book.Author, r.UserName, r.UserId))
            .OrderBy(r => r.Status == ReservationStatus.Pending ? 0 : 1)
            .ThenByDescending(r => r.RequestedAt)
            .ToList());
    }

    public async Task<ServiceResult> ConfirmAsync(string reservationId, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        ExpireOverdueReservations();

        var reservation = MockDataSeed.Reservations.FirstOrDefault(r => r.Id == reservationId);
        if (reservation == null)
        {
            return ServiceResult.Fail("Không tìm thấy đơn đặt giữ.");
        }

        if (reservation.Status != ReservationStatus.Pending)
        {
            return ServiceResult.Fail("Chỉ xác nhận được đơn đang chờ xác nhận.");
        }

        reservation.Status = ReservationStatus.Confirmed;
        MockDataSeed.Audit(AuditCategory.Reservation, "Xác nhận đặt giữ", reservation.Id, $"{reservation.UserName} - “{reservation.Book.Title}” ({reservation.CopyBarcode}).");
        return ServiceResult.Ok($"Đã xác nhận giữ sách cho {reservation.UserName} (bản {reservation.CopyBarcode}).");
    }

    public async Task<ServiceResult> RejectAsync(string reservationId, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        ExpireOverdueReservations();

        var reservation = MockDataSeed.Reservations.FirstOrDefault(r => r.Id == reservationId);
        if (reservation == null)
        {
            return ServiceResult.Fail("Không tìm thấy đơn đặt giữ.");
        }

        if (reservation.Status != ReservationStatus.Pending)
        {
            return ServiceResult.Fail("Chỉ từ chối được đơn đang chờ xác nhận.");
        }

        reservation.Status = ReservationStatus.Rejected;
        RestoreCopy(reservation);
        MockDataSeed.Audit(AuditCategory.Reservation, "Từ chối đặt giữ", reservation.Id, $"{reservation.UserName} - “{reservation.Book.Title}”.");
        return ServiceResult.Ok($"Đã từ chối đơn {reservation.Id}, sách trả về kho.");
    }

    public async Task<ServiceResult<Reservation?>> GetActiveReservationAsync(string userId, string bookId, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        ExpireOverdueReservations();
        return ServiceResult<Reservation?>.Ok(MockDataSeed.Reservations.FirstOrDefault(r => r.UserId == userId && r.Book.Id == bookId && r.IsActive));
    }

    public async Task<ServiceResult<Reservation>> ReserveAsync(string userId, string bookId, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        ExpireOverdueReservations();

        var user = MockDataSeed.Users.FirstOrDefault(u => u.Id == userId);
        if (user == null || !user.IsActive)
        {
            return ServiceResult<Reservation>.Fail("Tài khoản của bạn đang bị khóa nên không thể đặt giữ sách.");
        }

        // BR-05: nợ tiền phạt (đã ghi nhận khi trả sách, chưa thu) thì bị khóa mượn mới và đặt giữ
        var hasUnpaidFine = MockDataSeed.Loans.Any(l => l.BorrowerId == userId && l.HasUnpaidRecordedFine);
        if (hasUnpaidFine)
        {
            return ServiceResult<Reservation>.Fail("Bạn đang nợ tiền phạt. Vui lòng thanh toán trực tiếp tại quầy thủ thư trước khi đặt sách mới.");
        }

        var book = MockDataSeed.Books.FirstOrDefault(b => b.Id == bookId);
        if (book == null)
        {
            return ServiceResult<Reservation>.Fail("Không tìm thấy sách.");
        }

        var existing = MockDataSeed.Reservations.FirstOrDefault(r => r.UserId == userId && r.Book.Id == bookId && r.IsActive);
        if (existing != null)
        {
            return ServiceResult<Reservation>.Fail($"Bạn đã đặt giữ cuốn sách này (mã {existing.Id}).");
        }

        // Bản hỏng/mất (Unavailable) và bản đang mượn/giữ không tính khả dụng
        var copy = book.Copies.FirstOrDefault(c => c.Status == CopyStatus.Available);
        if (copy == null)
        {
            return ServiceResult<Reservation>.Fail("Sách hiện đã hết bản sao khả dụng nên không thể đặt giữ.");
        }

        var now = MockDataSeed.Now;
        var reservation = new Reservation
        {
            Id = $"RS-{_nextNumber++}",
            UserId = userId,
            Book = book,
            UserName = user.FullName,
            Status = ReservationStatus.Pending,
            CopyBarcode = copy.Barcode,
            RequestedAt = now,
            ExpiresAt = now.AddHours(LoanPolicy.ReservationHoldHours)
        };

        copy.Status = CopyStatus.Reserved;
        MockDataSeed.Reservations.Add(reservation);
        return ServiceResult<Reservation>.Ok(reservation, $"Đặt giữ thành công (mã {reservation.Id}). Sách được giữ trong {LoanPolicy.ReservationHoldHours} giờ.");
    }

    public async Task<ServiceResult> CancelAsync(string reservationId, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        ExpireOverdueReservations();

        var reservation = MockDataSeed.Reservations.FirstOrDefault(r => r.Id == reservationId);
        if (reservation == null)
        {
            return ServiceResult.Fail("Không tìm thấy đơn đặt giữ.");
        }

        if (!reservation.IsActive)
        {
            return ServiceResult.Fail("Đơn đặt giữ này không còn hiệu lực để hủy.");
        }

        reservation.Status = ReservationStatus.Cancelled;
        RestoreCopy(reservation);
        return ServiceResult.Ok("Hủy đặt giữ thành công.");
    }

    /// <summary>BR-04: quá thời hạn giữ thì đơn tự hết hạn và trả lại 1 bản sao khả dụng (BR-09).</summary>
    private static void ExpireOverdueReservations()
    {
        foreach (var reservation in MockDataSeed.Reservations.Where(r => r.IsActive && r.ExpiresAt <= MockDataSeed.Now).ToList())
        {
            reservation.Status = ReservationStatus.Expired;
            RestoreCopy(reservation);
        }
    }

    /// <summary>Trả bản sao đang giữ về kho (BR-09). Chỉ đổi khi bản vẫn ở trạng thái Reserved.</summary>
    private static void RestoreCopy(Reservation reservation)
    {
        var copy = reservation.Book.Copies.FirstOrDefault(c => c.Barcode == reservation.CopyBarcode);
        if (copy is { Status: CopyStatus.Reserved })
        {
            copy.Status = CopyStatus.Available;
        }

        reservation.CopyBarcode = string.Empty;
    }
}
