using LIBERO.Api.Data;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Domain;
using LIBERO.Api.Persistence;
using LIBERO.Contracts.Loans;
using Microsoft.EntityFrameworkCore;

namespace LIBERO.Api.Loans;

/// <summary>Truy vấn đọc chiếu phiếu mượn sang <see cref="LoanDto"/> (BR-03, BR-17).</summary>
public sealed class LoanQueries(LiberoDbContext db, IBusinessParametersProvider parametersProvider, TimeProvider clock)
{
    /// <summary>
    /// Đọc lại các phiếu vừa lập theo đúng thứ tự <paramref name="loanIds"/>. Phiếu không còn (không xảy ra sau commit) bị bỏ qua.
    /// </summary>
    public async Task<IReadOnlyList<LoanDto>> GetByIdsAsync(IReadOnlyCollection<int> loanIds, CancellationToken ct = default)
    {
        if (loanIds.Count == 0) return [];

        var dbIds = loanIds.Select(IdConversion.ToDb).ToArray();
        var rows = await db.Loans
            .AsNoTracking()
            .Where(l => dbIds.Contains(l.LoanId))
            .Select(l => new
            {
                l.LoanId,
                l.LoanCode,
                ReaderUserId = l.UserId,
                ReaderUserCode = l.User!.UserCode,
                ReaderName = l.User.FullName,
                l.BookCopyId,
                Barcode = l.BookCopy!.Barcode,
                BookId = l.BookCopy.BookId,
                BookTitle = l.BookCopy.Book!.Title,
                Isbn = l.BookCopy.Book.Isbn,
                CoverImageUrl = l.BookCopy.Book.CoverImageUrl,
                l.BorrowDate,
                l.DueDate,
                l.ReturnDate,
                l.RenewCount,
                l.Status,
                l.ReturnCondition,
                ReaderHasUnpaidFines = db.Fines.Any(f => f.Status == FineStatus.Unpaid && f.Loan!.UserId == l.UserId),
                BookReservedByOthers = db.Reservations.Any(r => r.BookId == l.BookCopy.BookId
                    && r.UserId != l.UserId
                    && (r.Status == Contracts.Reservations.ReservationStatus.Pending
                        || r.Status == Contracts.Reservations.ReservationStatus.Confirmed))
            })
            .ToListAsync(ct);

        var parameters = await parametersProvider.GetAsync(ct);
        var now = clock.GetUtcNow();
        var byId = rows.ToDictionary(r => r.LoanId);

        var result = new List<LoanDto>(rows.Count);
        foreach (var id in dbIds)
        {
            if (!byId.TryGetValue(id, out var r)) continue;

            var returned = r.Status == LoanStatus.Returned;
            var effectiveStatus = LoanRules.StatusAt(r.Status, r.DueDate, now);
            result.Add(new LoanDto
            {
                LoanId = IdConversion.ToContract(r.LoanId),
                LoanCode = r.LoanCode,
                ReaderUserCode = r.ReaderUserCode,
                ReaderName = r.ReaderName,
                BookCopyId = IdConversion.ToContract(r.BookCopyId),
                Barcode = r.Barcode,
                BookId = IdConversion.ToContract(r.BookId),
                BookTitle = r.BookTitle,
                Isbn = r.Isbn,
                CoverImageUrl = r.CoverImageUrl,
                BorrowDate = r.BorrowDate,
                DueDate = r.DueDate,
                ReturnDate = r.ReturnDate,
                RenewCount = r.RenewCount,
                Status = effectiveStatus,
                ReturnCondition = r.ReturnCondition,
                // Phiếu đã trả: số ngày trễ/phạt đã ghi nhận nằm ở bảng Fine (BE-303/304 bổ sung); ở đây chỉ tính cho phiếu mở.
                OverdueDays = returned ? 0 : LoanRules.OverdueDays(r.DueDate, now),
                FineAmount = returned ? 0m : LoanRules.ProvisionalFine(r.DueDate, now, parameters.FineRate),
                CanRenew = !returned && RenewalRules.CanRenew(new RenewalContext(
                    effectiveStatus, r.RenewCount, r.DueDate, now, r.ReaderHasUnpaidFines, r.BookReservedByOthers))
            });
        }

        return result;
    }
}
