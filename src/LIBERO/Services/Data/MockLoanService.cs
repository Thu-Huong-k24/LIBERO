using LIBERO.Data.Mock;
using LIBERO.Helpers;
using LIBERO.Models;

namespace LIBERO.Services.Data;

public sealed class MockLoanService : ILoanService
{
    private static readonly TimeSpan Latency = TimeSpan.FromMilliseconds(150);

    public async Task<PagedResult<Loan>> GetLoansAsync(LoanQuery query, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);

        var filtered = MockDataSeed.Loans
            .Where(l => query.BorrowerId == null || l.BorrowerId == query.BorrowerId)
            .Where(l => TextSearch.MatchesAny(query.Keyword, l.Id, l.BookTitle, l.BorrowerName, l.BorrowerId))
            .Where(l => query.Status == null || l.Status == query.Status)
            .OrderByDescending(l => l.BorrowDate)
            .ToList();

        var pageSize = Math.Max(1, query.PageSize);
        var pageCount = Math.Max(1, (int)Math.Ceiling(filtered.Count / (double)pageSize));
        var page = Math.Clamp(query.Page, 1, pageCount);
        var items = filtered.Skip((page - 1) * pageSize).Take(pageSize).ToList();

        return new PagedResult<Loan>(items, filtered.Count, page, pageSize);
    }

    public async Task<LoanSummary> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        var loans = MockDataSeed.Loans;
        return new LoanSummary(
            loans.Count(l => l.Status == LoanStatus.Borrowing),
            loans.Count(l => l.Status == LoanStatus.Overdue),
            loans.Sum(l => l.Fine));
    }

    public async Task<ServiceResult> RenewAsync(string loanId, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);

        var loan = MockDataSeed.Loans.FirstOrDefault(l => l.Id == loanId);
        if (loan == null)
        {
            return ServiceResult.Fail("Không tìm thấy phiếu mượn.");
        }

        var check = EvaluateRenewal(loan);
        if (!check.Success)
        {
            return check;
        }

        loan.DueDate = loan.DueDate.AddDays(LoanPolicy.RenewDays);
        loan.RenewalCount++;
        return ServiceResult.Ok($"Gia hạn thành công. Hạn trả mới: {loan.DueDate:dd/MM/yyyy}.");
    }

    public async Task<IReadOnlyDictionary<string, ServiceResult>> GetRenewalChecksAsync(string userId, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        return MockDataSeed.Loans
            .Where(l => l.BorrowerId == userId && l.Status != LoanStatus.Returned)
            .ToDictionary(l => l.Id, EvaluateRenewal);
    }

    /// <summary>BR-03: tối đa 1 lần; phiếu chưa quá hạn; (SRS) tài khoản không có sách quá hạn/nợ phạt; sách không bị độc giả khác đặt giữ.</summary>
    private static ServiceResult EvaluateRenewal(Loan loan)
    {
        if (loan.Status == LoanStatus.Returned)
        {
            return ServiceResult.Fail("Phiếu mượn này đã được trả.");
        }

        if (loan.RenewalCount >= LoanPolicy.MaxRenewals)
        {
            return ServiceResult.Fail("Mỗi lượt mượn chỉ được gia hạn 1 lần.");
        }

        if (loan.Status == LoanStatus.Overdue)
        {
            return ServiceResult.Fail("Sách đã quá hạn nên không thể gia hạn. Vui lòng trả sách tại quầy thủ thư.");
        }

        if (LoanPolicy.BlockRenewalWhenAccountHasOverdue)
        {
            var account = MockDataSeed.Loans.Where(l => l.BorrowerId == loan.BorrowerId).ToList();
            if (account.Any(l => l.Status == LoanStatus.Overdue))
            {
                return ServiceResult.Fail("Tài khoản đang có sách quá hạn. Hãy trả sách quá hạn tại quầy thủ thư trước khi gia hạn.");
            }

            if (account.Any(l => l.ReturnDate != null && l.Fine > 0 && !l.IsFinePaid))
            {
                return ServiceResult.Fail("Tài khoản đang nợ tiền phạt. Vui lòng thanh toán tại quầy thủ thư trước khi gia hạn.");
            }
        }

        var heldByOthers = MockDataSeed.Reservations.Any(
            r => r.IsActive && r.Book.Id == loan.BookId && r.UserId != loan.BorrowerId);
        if (heldByOthers)
        {
            return ServiceResult.Fail("Sách đang được độc giả khác đặt giữ nên không thể gia hạn.");
        }

        return ServiceResult.Ok();
    }
}
