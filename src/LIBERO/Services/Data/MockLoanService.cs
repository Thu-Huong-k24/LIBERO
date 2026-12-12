using LIBERO.Data.Mock;
using LIBERO.Helpers;
using LIBERO.Models;

namespace LIBERO.Services.Data;

public sealed class MockLoanService : ILoanService
{
    private static readonly TimeSpan Latency = TimeSpan.FromMilliseconds(150);
    private static int _nextNumber = 2500;

    public async Task<ServiceResult<PagedResult<Loan>>> GetLoansAsync(LoanQuery query, CancellationToken cancellationToken = default)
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

        return ServiceResult<PagedResult<Loan>>.Ok(new PagedResult<Loan>(items, filtered.Count, page, pageSize));
    }

    public async Task<ServiceResult<LoanSummary>> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        var loans = MockDataSeed.Loans;
        return ServiceResult<LoanSummary>.Ok(new LoanSummary(
            loans.Count(l => l.Status == LoanStatus.Borrowing),
            loans.Count(l => l.Status == LoanStatus.Overdue),
            loans.Sum(l => l.Fine),
            loans.Count(l => l.BorrowDate.Date == MockDataSeed.Now.Date),
            loans.Count(l => l.ReturnDate?.Date == MockDataSeed.Now.Date)));
    }

    public async Task<ServiceResult<BorrowEligibility>> GetBorrowEligibilityAsync(string memberId, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        return ServiceResult<BorrowEligibility>.Ok(Evaluate(memberId));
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
        var recordedDebt = loans.Where(l => l.HasUnpaidRecordedFine).Sum(l => l.Fine);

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

        return new BorrowEligibility(member, active, overdue.Count, recordedDebt, reason == null, reason, LoanPolicy.MaxActiveLoans);
    }

    /// <summary>true nếu mã trông như ISBN hoặc trùng ISBN/mã của một đầu sách (không phải mã vạch bản sao).</summary>
    private static bool IsBookLevelCode(string normalized)
    {
        var digits = normalized.Replace("-", string.Empty).Replace(" ", string.Empty);
        if (digits.Length is 10 or 13 && digits.All(char.IsDigit))
        {
            return true;
        }

        return MockDataSeed.Books.Any(b => string.Equals(b.Id, normalized, StringComparison.OrdinalIgnoreCase)
                                           || string.Equals(b.Isbn.Replace("-", string.Empty), digits, StringComparison.OrdinalIgnoreCase));
    }

    private const string BookLevelMessage = "Đây là ISBN/mã đầu sách, không dùng để mượn hoặc trả. Hãy quét mã vạch dán trên từng bản sao (dạng LB-000123).";

    public async Task<ServiceResult<ScannedCopy>> ScanCopyForBorrowAsync(string memberId, string code, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        var result = ValidateCopyForBorrow(memberId, code);
        return result.Success ? ServiceResult<ScannedCopy>.Ok(result.Value!) : ServiceResult<ScannedCopy>.Fail(result.Message!);
    }

    private static ServiceResult<ScannedCopy> ValidateCopyForBorrow(string memberId, string code)
    {
        var normalized = (code ?? string.Empty).Trim().ToUpperInvariant();
        if (normalized.Length == 0)
        {
            return ServiceResult<ScannedCopy>.Fail("Nhập hoặc quét mã vạch của bản sao.");
        }

        var scanned = MockDataSeed.FindCopy(normalized);
        if (scanned == null)
        {
            return ServiceResult<ScannedCopy>.Fail(IsBookLevelCode(normalized) ? BookLevelMessage : "Không tìm thấy bản sao với mã vạch này.");
        }

        var copy = scanned.Copy;
        switch (copy.Status)
        {
            case CopyStatus.Unavailable:
                return ServiceResult<ScannedCopy>.Fail($"Bản {copy.Barcode} không khả dụng ({(copy.Condition == CopyCondition.Lost ? "đã mất" : "đang hỏng")}), không thể cho mượn.");
            case CopyStatus.Borrowed:
                return ServiceResult<ScannedCopy>.Fail($"Bản {copy.Barcode} đang được độc giả khác mượn.");
            case CopyStatus.Reserved:
                var reservation = MockDataSeed.Reservations.FirstOrDefault(r => r.IsActive && r.CopyBarcode == copy.Barcode);
                if (reservation == null || !string.Equals(reservation.UserId, memberId?.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    return ServiceResult<ScannedCopy>.Fail($"Bản {copy.Barcode} đang được giữ cho độc giả khác.");
                }

                if (reservation.Status != ReservationStatus.Confirmed)
                {
                    return ServiceResult<ScannedCopy>.Fail($"Đơn đặt giữ {reservation.Id} chưa được xác nhận. Hãy xác nhận đơn trước khi cho mượn (BR-13).");
                }

                break;
        }

        var already = MockDataSeed.Loans.Any(l => l.Status != LoanStatus.Returned && l.BorrowerId.Equals(memberId?.Trim(), StringComparison.OrdinalIgnoreCase) && l.BookId == scanned.Book.Id);
        return already
            ? ServiceResult<ScannedCopy>.Fail($"Độc giả đang mượn một bản của “{scanned.Title}”. Mỗi đầu sách chỉ mượn một bản mỗi lần.")
            : ServiceResult<ScannedCopy>.Ok(scanned);
    }

    public async Task<ServiceResult<IReadOnlyList<Loan>>> CreateLoansAsync(string memberId, IReadOnlyList<string> copyBarcodes, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);

        var eligibility = Evaluate(memberId);
        if (!eligibility.IsEligible || eligibility.Member == null)
        {
            return ServiceResult<IReadOnlyList<Loan>>.Fail(eligibility.Reason ?? "Độc giả không đủ điều kiện mượn.");
        }

        if (copyBarcodes.Count == 0)
        {
            return ServiceResult<IReadOnlyList<Loan>>.Fail("Chưa có bản sao nào trong phiếu mượn.");
        }

        if (copyBarcodes.Select(c => c.Trim().ToUpperInvariant()).Distinct().Count() != copyBarcodes.Count)
        {
            return ServiceResult<IReadOnlyList<Loan>>.Fail("Phiếu mượn có mã vạch bị trùng.");
        }

        if (eligibility.ActiveLoans + copyBarcodes.Count > LoanPolicy.MaxActiveLoans)
        {
            return ServiceResult<IReadOnlyList<Loan>>.Fail(
                $"Độc giả đã mượn {eligibility.ActiveLoans}/{LoanPolicy.MaxActiveLoans}, chỉ được thêm tối đa {LoanPolicy.MaxActiveLoans - eligibility.ActiveLoans} cuốn.");
        }

        // Kiểm tra toàn bộ trước khi ghi để giao dịch không dở dang
        var scanned = new List<ScannedCopy>();
        foreach (var barcode in copyBarcodes)
        {
            var check = ValidateCopyForBorrow(eligibility.Member.Id, barcode);
            if (!check.Success)
            {
                return ServiceResult<IReadOnlyList<Loan>>.Fail(check.Message ?? "Bản sao không hợp lệ.");
            }

            if (scanned.Any(s => s.Book.Id == check.Value!.Book.Id))
            {
                return ServiceResult<IReadOnlyList<Loan>>.Fail($"Phiếu mượn có hai bản của “{check.Value!.Title}”.");
            }

            scanned.Add(check.Value!);
        }

        var now = MockDataSeed.Now;
        var created = new List<Loan>();
        foreach (var item in scanned)
        {
            var loan = new Loan
            {
                Id = $"TX-{_nextNumber++}",
                BookId = item.Book.Id,
                BookTitle = item.Book.Title,
                BorrowerId = eligibility.Member.Id,
                BorrowerName = eligibility.Member.FullName,
                Book = item.Book,
                CopyBarcode = item.Barcode,
                BorrowDate = now,
                DueDate = now.Date.AddDays(LoanPolicy.LoanDays),
                Status = LoanStatus.Borrowing,
                FinePerDay = LoanPolicy.FinePerDay,
                ProcessingFee = LoanPolicy.ProcessingFee
            };

            // BR-13: mượn từ đơn đặt giữ đã xác nhận thì hoàn tất đơn đó
            var reservation = MockDataSeed.Reservations.FirstOrDefault(r => r.IsActive && r.CopyBarcode == item.Barcode);
            if (reservation != null)
            {
                reservation.Status = ReservationStatus.Completed;
                reservation.CopyBarcode = string.Empty;
            }

            item.Copy.Status = CopyStatus.Borrowed;
            MockDataSeed.Loans.Add(loan);
            MockDataSeed.Audit(AuditCategory.Borrowing, "Lập phiếu mượn", loan.Id, $"{loan.BorrowerName} mượn “{loan.BookTitle}” ({loan.CopyBarcode}), hạn {loan.DueDate:dd/MM/yyyy}.");
            created.Add(loan);
        }

        return ServiceResult<IReadOnlyList<Loan>>.Ok(created, $"Mượn sách thành công: {created.Count} cuốn, hạn trả {created[0].DueDate:dd/MM/yyyy}.");
    }

    public async Task<ServiceResult<Loan>> FindActiveLoanAsync(string code, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);

        var normalized = (code ?? string.Empty).Trim().ToUpperInvariant();
        if (normalized.Length == 0)
        {
            return ServiceResult<Loan>.Fail("Nhập hoặc quét mã vạch của bản sao cần trả.");
        }

        var loan = MockDataSeed.Loans.FirstOrDefault(l => l.Status != LoanStatus.Returned
            && (string.Equals(l.CopyBarcode, normalized, StringComparison.OrdinalIgnoreCase) || string.Equals(l.Id, normalized, StringComparison.OrdinalIgnoreCase)));
        if (loan != null)
        {
            return ServiceResult<Loan>.Ok(loan);
        }

        if (MockDataSeed.FindCopy(normalized) is { } scanned)
        {
            return ServiceResult<Loan>.Fail($"Bản {scanned.Barcode} (“{scanned.Title}”) hiện không có phiếu mượn đang mở.");
        }

        return ServiceResult<Loan>.Fail(IsBookLevelCode(normalized) ? BookLevelMessage : "Không tìm thấy bản sao hay phiếu mượn nào khớp với mã này.");
    }

    public async Task<ServiceResult<decimal>> CollectFinesAsync(string memberId, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        var debts = MockDataSeed.Loans.Where(l => l.BorrowerId == memberId && l.HasUnpaidRecordedFine).ToList();
        if (debts.Count == 0)
        {
            return ServiceResult<decimal>.Fail("Độc giả không có khoản nợ phạt nào cần thu.");
        }

        var total = debts.Sum(l => l.Fine);
        foreach (var loan in debts)
        {
            loan.IsFinePaid = true;
            loan.FinePaidAt = MockDataSeed.Now;
            loan.FineCollectedBy = MockDataSeed.CurrentUserId;
        }

        MockDataSeed.Audit(AuditCategory.Borrowing, "Thu tiền phạt", memberId, $"Thu {total:N0} ₫ tiền mặt ({debts.Count} khoản).");
        return ServiceResult<decimal>.Ok(total, $"Đã thu {total:N0} ₫ tiền mặt, xóa nợ phạt của độc giả.");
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
        // BR-35: dùng mức phạt/phí đã chụp lúc lập phiếu (đổi cấu hình không áp ngược)
        var lateFine = LoanPolicy.LateFine(loan.DueDate, now, loan.FinePerDay);
        var compensation = condition == ReturnCondition.Good || loan.Book == null ? 0 : LoanPolicy.Compensation(loan.Book.Price, loan.ProcessingFee);
        var total = lateFine + compensation;

        loan.ReturnDate = now;
        loan.Status = LoanStatus.Returned;
        loan.ReturnCondition = condition;
        loan.Fine = total;
        loan.IsFinePaid = total > 0 && feeCollected;
        loan.FinePaidAt = loan.IsFinePaid ? now : null;
        loan.FineCollectedBy = loan.IsFinePaid ? MockDataSeed.CurrentUserId : null;

        // BR-09 / BR-18: bản tốt trở lại kho; bản hỏng/mất chuyển Unavailable, không tính khả dụng
        var scanned = MockDataSeed.FindCopy(loan.CopyBarcode);
        if (scanned != null)
        {
            scanned.Copy.Status = condition == ReturnCondition.Good ? CopyStatus.Available : CopyStatus.Unavailable;
            scanned.Copy.Condition = condition switch { ReturnCondition.Damaged => CopyCondition.Damaged, ReturnCondition.Lost => CopyCondition.Lost, _ => CopyCondition.Good };
            scanned.Copy.Note = condition == ReturnCondition.Good ? string.Empty : $"Ghi nhận khi trả sách ({loan.Id}).";
        }

        MockDataSeed.Audit(AuditCategory.Borrowing, condition == ReturnCondition.Good ? "Ghi nhận trả sách" : $"Ghi nhận trả sách {(condition == ReturnCondition.Lost ? "mất" : "hỏng")}", loan.Id,
            $"{loan.BorrowerName} trả {loan.CopyBarcode}; phí {total:N0} ₫{(total > 0 ? (loan.IsFinePaid ? " đã thu" : " ghi nợ") : string.Empty)}.");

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

    public async Task<ServiceResult<IReadOnlyDictionary<string, ServiceResult>>> GetRenewalChecksAsync(string userId, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        return ServiceResult<IReadOnlyDictionary<string, ServiceResult>>.Ok(MockDataSeed.Loans
            .Where(l => l.BorrowerId == userId && l.Status != LoanStatus.Returned)
            .ToDictionary(l => l.Id, EvaluateRenewal));
    }

    public async Task<ServiceResult<IReadOnlyList<FineItem>>> GetMyFinesAsync(string userId, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        var items = new List<FineItem>();
        foreach (var loan in MockDataSeed.Loans.Where(l => l.BorrowerId == userId && l.ReturnDate != null && l.Fine > 0))
        {
            var returned = loan.ReturnDate!.Value;
            var late = LoanPolicy.LateFine(loan.DueDate, returned, loan.FinePerDay);
            var comp = loan.ReturnCondition is null or ReturnCondition.Good || loan.Book == null
                ? 0m
                : LoanPolicy.Compensation(loan.Book.Price, loan.ProcessingFee);

            if (late > 0m && comp > 0m && late + comp == loan.Fine)
            {
                items.Add(NewMockFineItem(loan, $"{loan.Id}-late", $"Trả trễ {Math.Max(1, (returned.Date - loan.DueDate.Date).Days)} ngày", late, returned));
                items.Add(NewMockFineItem(loan, $"{loan.Id}-comp", loan.ReturnCondition == ReturnCondition.Lost ? "Làm mất sách" : "Làm hỏng sách", comp, returned));
            }
            else
            {
                var reason = loan.ReturnCondition switch
                {
                    ReturnCondition.Lost => "Làm mất sách",
                    ReturnCondition.Damaged => "Làm hỏng sách",
                    _ => $"Trả trễ {Math.Max(1, (returned.Date - loan.DueDate.Date).Days)} ngày"
                };
                items.Add(NewMockFineItem(loan, loan.Id, reason, loan.Fine, returned));
            }
        }

        return ServiceResult<IReadOnlyList<FineItem>>.Ok(items);
    }

    public async Task<ServiceResult<int>> GetMaxActiveLoansAsync(CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        return ServiceResult<int>.Ok(LoanPolicy.MaxActiveLoans);
    }

    private static FineItem NewMockFineItem(Loan loan, string id, string reason, decimal amount, DateTime createdAt) => new()
    {
        Id = id,
        LoanId = loan.Id,
        LoanCode = loan.Id,
        BookId = loan.BookId,
        BookTitle = loan.BookTitle,
        Reason = reason,
        Amount = amount,
        IsPaid = loan.IsFinePaid,
        IsProvisional = false,
        CreatedAt = createdAt,
        PaidAt = loan.FinePaidAt,
        Book = loan.Book
    };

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

            if (account.Any(l => l.HasUnpaidRecordedFine))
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
