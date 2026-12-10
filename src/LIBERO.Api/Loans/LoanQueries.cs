using LIBERO.Api.Data;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Domain;
using LIBERO.Api.Middleware;
using LIBERO.Api.Persistence;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Loans;
using Microsoft.EntityFrameworkCore;

namespace LIBERO.Api.Loans;

/// <summary>Truy vấn đọc chiếu phiếu mượn sang <see cref="LoanDto"/> và khoản phạt sang <see cref="FineDto"/> (BR-03, BR-17, BE-304).</summary>
public sealed class LoanQueries(LiberoDbContext db, IBusinessParametersProvider parametersProvider, TimeProvider clock)
{
    public const int MaxPageSize = 100;

    /// <summary>
    /// Danh sách phiếu mượn phân trang của chính độc giả (CONTRACT_MAPPING #36, FR-LOAN-01/02, BR-03, BR-17).
    /// </summary>
    public async Task<PagedResult<LoanDto>> GetMyLoansAsync(int readerId, MyLoansQuery query, CancellationToken ct = default)
    {
        ValidatePaging(query);

        var dbReaderId = IdConversion.ToDb(readerId);
        var q = db.Loans.AsNoTracking().Where(l => l.UserId == dbReaderId);
        if (query.OnlyActive)
            q = q.Where(l => l.Status != LoanStatus.Returned);

        var totalCount = await q.CountAsync(ct);
        var offset = ((long)query.Page - 1) * query.PageSize;
        if (offset >= totalCount || offset > int.MaxValue)
        {
            return new PagedResult<LoanDto>
            {
                Items = Array.Empty<LoanDto>(),
                Page = query.Page,
                PageSize = query.PageSize,
                TotalCount = totalCount
            };
        }

        var pageIds = await q
            .OrderByDescending(l => l.BorrowDate)
            .ThenByDescending(l => l.LoanId)
            .Skip((int)offset)
            .Take(query.PageSize)
            .Select(l => l.LoanId)
            .ToListAsync(ct);

        var items = await GetByIdsAsync(pageIds.Select(IdConversion.ToContract).ToList(), ct);
        return new PagedResult<LoanDto>
        {
            Items = items,
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = totalCount
        };
    }

    /// <summary>
    /// Danh sách khoản phạt phân trang cho thủ thư tra cứu và thu phạt (CONTRACT_MAPPING #54, BE-306, FR-DESK-07, D-01).
    /// Lọc theo mã thẻ độc giả (<see cref="FineSearchQuery.UserCode"/>, không phân biệt hoa/thường) và trạng thái khoản phạt.
    /// </summary>
    public async Task<PagedResult<FineDto>> GetFinesAsync(FineSearchQuery query, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var errors = CollectPagingErrors(query);
        var trimmedCode = query.UserCode?.Trim();
        if (!string.IsNullOrEmpty(trimmedCode) && trimmedCode.Length > ValidationLimits.UserCodeMaxLength)
        {
            errors[nameof(FineSearchQuery.UserCode)] =
                [$"Mã thẻ độc giả tối đa {ValidationLimits.UserCodeMaxLength} ký tự."];
        }

        if (query.Status.HasValue && !Enum.IsDefined(query.Status.Value))
            errors[nameof(FineSearchQuery.Status)] = ["Trạng thái khoản phạt không hợp lệ."];

        if (errors.Count > 0)
            throw ApiException.Validation(errors);

        var q = db.Fines.AsNoTracking();
        if (!string.IsNullOrEmpty(trimmedCode))
        {
            var normalizedCode = trimmedCode.ToLowerInvariant();
            q = q.Where(f => f.Loan!.User!.UserCode.ToLower() == normalizedCode);
        }

        if (query.Status.HasValue)
            q = q.Where(f => f.Status == query.Status.Value);

        return await PageFinesAsync(q, query, ct);
    }

    /// <summary>
    /// Danh sách khoản phạt phân trang của chính độc giả, mới nhất trước (CONTRACT_MAPPING #38, FR-LOAN-03, BR-16).
    /// </summary>
    public async Task<PagedResult<FineDto>> GetMyFinesAsync(int readerId, PagedQuery query, CancellationToken ct = default)
    {
        ValidatePaging(query);

        var dbReaderId = IdConversion.ToDb(readerId);
        var q = db.Fines.AsNoTracking().Where(f => f.Loan!.UserId == dbReaderId);

        return await PageFinesAsync(q, query, ct);
    }

    private async Task<PagedResult<FineDto>> PageFinesAsync(IQueryable<Fine> q, PagedQuery query, CancellationToken ct)
    {
        var totalCount = await q.CountAsync(ct);
        var offset = ((long)query.Page - 1) * query.PageSize;
        if (offset >= totalCount || offset > int.MaxValue)
        {
            return new PagedResult<FineDto>
            {
                Items = Array.Empty<FineDto>(),
                Page = query.Page,
                PageSize = query.PageSize,
                TotalCount = totalCount
            };
        }

        var pageFineIds = await q
            .OrderByDescending(f => f.AssessedAt)
            .ThenByDescending(f => f.FineId)
            .Skip((int)offset)
            .Take(query.PageSize)
            .Select(f => f.FineId)
            .ToListAsync(ct);

        var items = await GetFinesByIdsAsync(pageFineIds.Select(IdConversion.ToContract).ToList(), ct);
        return new PagedResult<FineDto>
        {
            Items = items,
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = totalCount
        };
    }

    private static void ValidatePaging(PagedQuery query)
    {
        var errors = CollectPagingErrors(query);
        if (errors.Count > 0)
            throw ApiException.Validation(errors);
    }

    private static Dictionary<string, string[]> CollectPagingErrors(PagedQuery query)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (query.Page < 1)
            errors[nameof(PagedQuery.Page)] = ["Số trang phải từ 1."];
        if (query.PageSize < 1 || query.PageSize > MaxPageSize)
            errors[nameof(PagedQuery.PageSize)] = [$"Số dòng mỗi trang phải từ 1 đến {MaxPageSize}."];
        return errors;
    }
    /// <summary>
    /// Đọc lại các phiếu vừa lập theo đúng thứ tự <paramref name="loanIds"/>. Phiếu không còn (không xảy ra sau commit) bị bỏ qua.
    /// </summary>
    public async Task<IReadOnlyList<LoanDto>> GetByIdsAsync(IReadOnlyCollection<int> loanIds, CancellationToken ct = default)
    {
        if (loanIds.Count == 0) return [];

        var dbIds = loanIds.Select(IdConversion.ToDb).ToArray();
        var parameters = await parametersProvider.GetAsync(ct);
        var now = clock.GetUtcNow();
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
                        || r.Status == Contracts.Reservations.ReservationStatus.Confirmed)
                    && r.ExpirationDate >= now),
                RecordedOverdueDays = db.Fines
                    .Where(f => f.LoanId == l.LoanId && f.FineType == FineType.Overdue)
                    .Select(f => (int?)f.OverdueDays)
                    .FirstOrDefault() ?? 0,
                RecordedFineAmount = db.Fines
                    .Where(f => f.LoanId == l.LoanId)
                    .Sum(f => (decimal?)f.Amount) ?? 0m
            })
            .ToListAsync(ct);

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
                OverdueDays = returned ? r.RecordedOverdueDays : LoanRules.OverdueDays(r.DueDate, now),
                FineAmount = returned ? r.RecordedFineAmount : LoanRules.ProvisionalFine(r.DueDate, now, parameters.FineRate),
                CanRenew = !returned && RenewalRules.CanRenew(new RenewalContext(
                    effectiveStatus, r.RenewCount, r.DueDate, now, r.ReaderHasUnpaidFines, r.BookReservedByOthers))
            });
        }

        return result;
    }

    /// <summary>Đọc các khoản phạt theo đúng thứ tự <paramref name="fineIds"/> (BR-05, BR-06, BR-16).</summary>
    public async Task<IReadOnlyList<FineDto>> GetFinesByIdsAsync(IReadOnlyCollection<int> fineIds, CancellationToken ct = default)
    {
        if (fineIds.Count == 0) return [];

        var dbIds = fineIds.Select(IdConversion.ToDb).ToArray();
        var rows = await db.Fines
            .AsNoTracking()
            .Where(f => dbIds.Contains(f.FineId))
            .Select(f => new
            {
                f.FineId,
                LoanCode = f.Loan!.LoanCode,
                ReaderUserCode = f.Loan.User!.UserCode,
                ReaderName = f.Loan.User.FullName,
                f.FineType,
                f.OverdueDays,
                f.Amount,
                f.Reason,
                f.Status,
                f.AssessedAt,
                f.PaidAt
            })
            .ToListAsync(ct);

        var byId = rows.ToDictionary(r => r.FineId);
        var result = new List<FineDto>(rows.Count);
        foreach (var id in dbIds)
        {
            if (!byId.TryGetValue(id, out var f)) continue;

            result.Add(new FineDto
            {
                FineId = IdConversion.ToContract(f.FineId),
                LoanCode = f.LoanCode,
                ReaderUserCode = f.ReaderUserCode,
                ReaderName = f.ReaderName,
                FineType = f.FineType,
                OverdueDays = f.FineType == FineType.Overdue ? f.OverdueDays : null,
                Amount = f.Amount,
                Reason = f.Reason,
                Status = f.Status,
                CreatedAt = f.AssessedAt,
                PaidAt = f.PaidAt
            });
        }

        return result;
    }
}
