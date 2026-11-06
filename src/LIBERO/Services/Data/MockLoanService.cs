using LIBERO.Data.Mock;
using LIBERO.Helpers;
using LIBERO.Models;

namespace LIBERO.Services.Data;

public sealed class MockLoanService : ILoanService
{
    private static readonly TimeSpan Latency = TimeSpan.FromMilliseconds(150);
    private static int _nextNumber = 2407;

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
            loans.Sum(l => l.Fine),
            loans.Count(l => l.BorrowDate.Date == MockDataSeed.Now.Date),
            loans.Count(l => l.ReturnDate?.Date == MockDataSeed.Now.Date));
    }

    public async Task<BorrowEligibility> GetBorrowEligibilityAsync(string memberId, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        return Evaluate(memberId);
    }

    /// <summary>
    /// BR-07 / UC-10 bước 2. "Nợ phạt" ở đây là khoản đã ghi nhận khi trả sách mà chưa thu (BR-05); khoản tạm tính của sách
    /// đang quá hạn chưa phải nợ đã ghi nhận nhưng sách quá hạn tự nó đã chặn mượn.
    /// </summary>
    private static BorrowEligibility Evaluate(string memberId)
    {
        var id = (memberId ?? string.Empty).Trim();
        var member = MockDataSeed.Users.FirstOrDefault(u => string.Equals(u.Id, id, StringComparison.OrdinalIgnoreCase));
        if (member == null)
        {
            return new BorrowEligibility(null, 0, 0, 0, false, "Không tìm thấy độc giả với mã này.");
        }

        var loans = MockDataSeed.Loans.Where(l => l.BorrowerId == member.Id).ToList();
        var active = loans.Count(l => l.Status != LoanStatus.Returned);
        var overdue = loans.Where(l => l.Status == LoanStatus.Overdue).ToList();
        var recordedDebt = loans.Where(l => l.ReturnDate != null && l.Fine > 0 && !l.IsFinePaid).Sum(l => l.Fine);

        string? reason = null;
        if (member.Role != UserRole.Reader)
        {
            reason = "Mã này không phải tài khoản độc giả.";
        }
        else if (!member.IsActive)
        {
            reason = "Tài khoản độc giả đang bị khóa.";
        }
        else if (recordedDebt > 0)
        {
            reason = $"Tài khoản nợ phạt {recordedDebt:N0} ₫. Cần thanh toán trước khi mượn.";
        }
        else if (overdue.Count > 0)
        {
            reason = $"Độc giả có {overdue.Count} sách quá hạn chưa trả (phạt tạm tính {overdue.Sum(l => l.Fine):N0} ₫).";
        }
        else if (active >= LoanPolicy.MaxActiveLoans)
        {
            reason = $"Đã mượn tối đa {LoanPolicy.MaxActiveLoans}/{LoanPolicy.MaxActiveLoans} cuốn.";
        }

        return new BorrowEligibility(member, active, overdue.Count, recordedDebt, reason == null, reason);
    }

    public async Task<ServiceResult<IReadOnlyList<Loan>>> CreateLoansAsync(string memberId, IReadOnlyList<string> bookIds, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);

        var eligibility = Evaluate(memberId);
        if (!eligibility.IsEligible || eligibility.Member == null)
        {
            return ServiceResult<IReadOnlyList<Loan>>.Fail(eligibility.Reason ?? "Độc giả không đủ điều kiện mượn.");
        }

        if (bookIds.Count == 0)
        {
            return ServiceResult<IReadOnlyList<Loan>>.Fail("Chưa có cuốn sách nào trong phiếu mượn.");
        }

        if (bookIds.Distinct().Count() != bookIds.Count)
        {
            return ServiceResult<IReadOnlyList<Loan>>.Fail("Phiếu mượn có sách bị trùng.");
        }

        if (eligibility.ActiveLoans + bookIds.Count > LoanPolicy.MaxActiveLoans)
        {
            return ServiceResult<IReadOnlyList<Loan>>.Fail(
                $"Độc giả đã mượn {eligibility.ActiveLoans}/{LoanPolicy.MaxActiveLoans}, chỉ được thêm tối đa {LoanPolicy.MaxActiveLoans - eligibility.ActiveLoans} cuốn.");
        }

        // Kiểm tra toàn bộ trước khi ghi để giao dịch không dở dang
        var books = new List<Book>();
        foreach (var bookId in bookIds)
        {
            var book = MockDataSeed.Books.FirstOrDefault(b => b.Id == bookId);
            if (book == null)
            {
                return ServiceResult<IReadOnlyList<Loan>>.Fail("Không tìm thấy một trong các cuốn sách.");
            }

            if (book.AvailableCopies < 1)
            {
                return ServiceResult<IReadOnlyList<Loan>>.Fail($"“{book.Title}” đã hết hoặc đang được người khác đặt giữ.");
            }

            books.Add(book);
        }

        var now = MockDataSeed.Now;
        var created = new List<Loan>();
        foreach (var book in books)
        {
            var loan = new Loan
            {
                Id = $"TX-{_nextNumber++}",
                BookId = book.Id,
                BookTitle = book.Title,
                BorrowerId = eligibility.Member.Id,
                BorrowerName = eligibility.Member.FullName,
                Book = book,
                BorrowDate = now,
                DueDate = now.Date.AddDays(LoanPolicy.LoanDays),
                Status = LoanStatus.Borrowing
            };

            MockDataSeed.Loans.Add(loan);
            book.AvailableCopies--;
            created.Add(loan);
        }

        return ServiceResult<IReadOnlyList<Loan>>.Ok(created, $"Mượn sách thành công: {created.Count} cuốn, hạn trả {created[0].DueDate:dd/MM/yyyy}.");
    }

    public async Task<IReadOnlyList<Loan>> FindActiveLoansAsync(string code, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);

        static string Normalize(string? value) => (value ?? string.Empty).Replace("-", string.Empty).Replace(" ", string.Empty).Trim().ToUpperInvariant();
        var wanted = Normalize(code);
        if (wanted.Length == 0)
        {
            return Array.Empty<Loan>();
        }

        return MockDataSeed.Loans
            .Where(l => l.Status != LoanStatus.Returned)
            .Where(l => Normalize(l.Id) == wanted || Normalize(l.BookId) == wanted || Normalize(l.Book?.Isbn) == wanted)
            .OrderBy(l => l.DueDate)
            .ToList();
    }

    public async Task<ServiceResult<Loan>> ReturnBookAsync(string loanId, ReturnCondition condition, bool feeCollected, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);

        var loan = MockDataSeed.Loans.FirstOrDefault(l => l.Id == loanId);
        if (loan == null)
        {
            return ServiceResult<Loan>.Fail("Không tìm thấy phiếu mượn.");
        }

        if (loan.Status == LoanStatus.Returned)
        {
            return ServiceResult<Loan>.Fail("Phiếu mượn này đã được trả.");
        }

        var now = MockDataSeed.Now;
        var lateFine = LoanPolicy.LateFine(loan.DueDate, now);
        var compensation = condition == ReturnCondition.Good || loan.Book == null ? 0 : LoanPolicy.Compensation(loan.Book.Price);
        var total = lateFine + compensation;

        loan.ReturnDate = now;
        loan.Status = LoanStatus.Returned;
        loan.ReturnCondition = condition;
        loan.Fine = total;
        loan.IsFinePaid = total > 0 && feeCollected;

        // BR-09: tăng khả dụng khi trả (không vượt tổng). SRS chưa quy định tồn kho cho sách Hỏng/Mất
        // nên chỉ tăng khi sách còn tốt; hai trường hợp kia chờ quy định bổ sung.
        if (condition == ReturnCondition.Good && loan.Book != null && loan.Book.AvailableCopies < loan.Book.TotalCopies)
        {
            loan.Book.AvailableCopies++;
        }

        var message = total == 0
            ? "Trả sách thành công, đã cập nhật tồn kho."
            : feeCollected
                ? $"Trả sách thành công, đã ghi nhận thu {total:N0} ₫ tiền mặt."
                : $"Đã ghi nhận trả sách. Khoản {total:N0} ₫ chưa thu được ghi nhận là nợ phạt (khóa mượn mới và đặt giữ theo BR-05).";
        return ServiceResult<Loan>.Ok(loan, message);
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
