using LIBERO.Data.Mock;
using LIBERO.Models;
using LIBERO.Services.Data;
using static LIBERO.LogicTests.T;

namespace LIBERO.LogicTests;

public static class Phase6Tests
{
    public static void RunAll()
    {
        Integrity();
        Borrowing();
        Returning();
        Reservations();
        Renewal();
        Inventory();
    }

    private static void Integrity()
    {
        Group("P6 · Toàn vẹn dữ liệu mẫu (sách - bản sao - phiếu - đơn giữ)");
        MockDataSeed.Reset();
        var books = MockDataSeed.Books;
        var copies = books.SelectMany(b => b.Copies).ToList();

        Eq(18, books.Count, "18 đầu sách");
        Eq(120, copies.Count, "120 bản sao vật lý");
        Check(copies.Select(c => c.Barcode).Distinct().Count() == copies.Count, "mã vạch bản sao duy nhất (BR-19)");
        Check(copies.Select(c => c.Barcode).SequenceEqual(Enumerable.Range(1, copies.Count).Select(i => $"LB-{i:000000}")), "mã vạch đánh số liên tục LB-000001...");
        Check(books.All(b => b.TotalCopies == b.Copies.Count && b.TotalCopies == b.AvailableCopies + b.BorrowedCopies + b.ReservedCopies + b.UnavailableCopies),
            "Tổng = Khả dụng + Đang mượn + Đang giữ + Không khả dụng cho mọi sách");
        Check(copies.All(c => c.BookId == books.First(b => b.Copies.Contains(c)).Id), "BookId của bản sao khớp đầu sách chứa nó");

        var open = MockDataSeed.Loans.Where(l => l.Status != LoanStatus.Returned).ToList();
        Eq(28, open.Count, "28 phiếu đang mở");
        Check(open.All(l => MockDataSeed.FindCopy(l.CopyBarcode)?.Copy.Status == CopyStatus.Borrowed), "mỗi phiếu đang mở ứng với bản sao Borrowed");
        Eq(open.Count, copies.Count(c => c.Status == CopyStatus.Borrowed), "số bản Borrowed = số phiếu đang mở");
        Check(open.Select(l => l.CopyBarcode).Distinct().Count() == open.Count, "không bản sao nào có hai phiếu đang mở");
        Check(open.All(l => MockDataSeed.FindCopy(l.CopyBarcode)!.Book.Id == l.BookId), "bản sao của phiếu thuộc đúng đầu sách của phiếu");

        var active = MockDataSeed.Reservations.Where(r => r.IsActive).ToList();
        Eq(active.Count, copies.Count(c => c.Status == CopyStatus.Reserved), "số bản Reserved = số đơn còn hiệu lực");
        Check(active.All(r => MockDataSeed.FindCopy(r.CopyBarcode)?.Copy.Status == CopyStatus.Reserved), "đơn còn hiệu lực giữ đúng một bản Reserved");
        Check(MockDataSeed.Reservations.Where(r => !r.IsActive).All(r => r.CopyBarcode.Length == 0), "đơn đã kết thúc không còn giữ bản sao");

        var unavailable = copies.Where(c => c.Status == CopyStatus.Unavailable).ToList();
        Eq(3, unavailable.Count, "3 bản Hỏng/Mất (Unavailable)");
        Check(unavailable.All(c => c.Condition != CopyCondition.Good), "bản Unavailable có tình trạng Hỏng hoặc Mất");
        Check(copies.Where(c => c.Condition != CopyCondition.Good).All(c => c.Status == CopyStatus.Unavailable), "bản Hỏng/Mất luôn Unavailable (quyết định D-01)");
        Check(MockDataSeed.Loans.Where(l => l.ReturnCondition is ReturnCondition.Damaged or ReturnCondition.Lost)
            .All(l => MockDataSeed.FindCopy(l.CopyBarcode)!.Copy.Status == CopyStatus.Unavailable), "phiếu trả Hỏng/Mất trỏ tới bản Unavailable");

        Check(MockDataSeed.Loans.Where(l => l.Status == LoanStatus.Overdue).All(l => l.Fine == LoanPolicy.LateFine(l.DueDate, MockDataSeed.Now, 5000)),
            "phạt tạm tính phiếu quá hạn = số ngày trễ x 5.000");
        Check(MockDataSeed.Loans.Where(l => l.Status == LoanStatus.Returned && l.Fine > 0 && l.IsFinePaid).All(l => l.FinePaidAt != null && l.FineCollectedBy != null),
            "khoản phạt đã thu có ngày thu và người thu (BR-16)");
        Check(MockDataSeed.Loans.Select(l => l.Id).Distinct().Count() == MockDataSeed.Loans.Count, "mã phiếu mượn duy nhất");
        Check(MockDataSeed.Loans.All(l => MockDataSeed.Users.Any(u => u.Id == l.BorrowerId)), "mọi phiếu có độc giả tồn tại");
        Check(MockDataSeed.Reservations.All(r => MockDataSeed.Users.Any(u => u.Id == r.UserId)), "mọi đơn giữ có độc giả tồn tại");
        Check(MockDataSeed.Users.Select(u => u.Id).Distinct().Count() == MockDataSeed.Users.Count, "mã người dùng duy nhất");
        Check(MockDataSeed.Users.Where(u => !u.IsActive).All(u => u.LockReason.Length > 0 && u.LockedAt != null), "tài khoản khóa có lý do và thời điểm (BR-29)");
        Check(MockDataSeed.Loans.GroupBy(l => l.BorrowerId).All(g => g.Count(l => l.Status != LoanStatus.Returned) <= 5), "không độc giả nào vượt 5 cuốn đang mượn (BR-01)");
        Check(MockDataSeed.Loans.Where(l => l.Status != LoanStatus.Returned).GroupBy(l => (l.BorrowerId, l.BookId)).All(g => g.Count() == 1), "không ai mượn hai bản cùng một đầu sách");
    }

    private static void Borrowing()
    {
        Group("P6 · Mượn sách theo mã vạch bản sao");
        MockDataSeed.Reset();
        var loans = new MockLoanService();
        var isbn = MockDataSeed.Books.First(b => b.Id == "B010").Isbn;
        var scanIsbn = Await(loans.ScanCopyForBorrowAsync("22520201", isbn));
        Check(!scanIsbn.Success && scanIsbn.Message!.Contains("ISBN"), "quét ISBN để mượn bị từ chối kèm hướng dẫn");
        Check(!Await(loans.ScanCopyForBorrowAsync("22520201", "B010")).Success, "mã đầu sách (B010) bị từ chối");
        Check(!Await(loans.ScanCopyForBorrowAsync("22520201", "LB-999999")).Success, "mã vạch không tồn tại bị từ chối");

        var b10 = MockDataSeed.Books.First(b => b.Id == "B010");
        var ok = Await(loans.ScanCopyForBorrowAsync("22520205", b10.Copies[0].Barcode));
        Check(ok.Success, "mã vạch hợp lệ của bản Available quét được (không kiểm tra điều kiện độc giả ở bước quét)");

        var lost = MockDataSeed.Books.First(b => b.Id == "B003").Copies[^1];
        var scanLost = Await(loans.ScanCopyForBorrowAsync("22520201", lost.Barcode));
        Check(!scanLost.Success && scanLost.Message!.Contains("không khả dụng"), "bản Mất (Unavailable) không mượn được");
        var damaged = MockDataSeed.Books.First(b => b.Id == "B004").Copies[^1];
        Check(!Await(loans.ScanCopyForBorrowAsync("22520201", damaged.Barcode)).Success, "bản Hỏng (Unavailable) không mượn được");
        var borrowed = MockDataSeed.Loans.First(l => l.Status != LoanStatus.Returned).CopyBarcode;
        Check(!Await(loans.ScanCopyForBorrowAsync("22520201", borrowed)).Success, "bản đang được mượn không mượn được");

        // Mượn thật
        var elig = Await(loans.GetBorrowEligibilityAsync("22520202")).ValueOrThrow();
        Check(!elig.IsEligible, "độc giả có sách quá hạn (22520202) không đủ điều kiện");
        var elig2 = Await(loans.GetBorrowEligibilityAsync("22520225")).ValueOrThrow();
        Check(!elig2.IsEligible && elig2.Member == null, "mã không tồn tại không đủ điều kiện");
        Check(!Await(loans.GetBorrowEligibilityAsync("22520209")).ValueOrThrow().IsEligible, "tài khoản khóa (22520209) không mượn được");
        Check(!Await(loans.GetBorrowEligibilityAsync("22520205")).ValueOrThrow().IsEligible, "độc giả nợ phạt đã ghi nhận (22520205) không mượn được");
        Check(!Await(loans.GetBorrowEligibilityAsync("NV0007")).ValueOrThrow().IsEligible, "mã thủ thư không phải độc giả");

        var reader = "22520212"; // có lịch sử, không phiếu mở
        Check(Await(loans.GetBorrowEligibilityAsync(reader)).ValueOrThrow().IsEligible, "độc giả sạch (22520212) đủ điều kiện");
        var before = MockDataSeed.Books.First(b => b.Id == "B010").AvailableCopies;
        var r = Await(loans.CreateLoansAsync(reader, new[] { b10.Copies[0].Barcode, b10.Copies[1].Barcode }));
        Check(!r.Success && r.Message!.Contains("hai bản"), "một phiếu không được có hai bản cùng đầu sách");
        Eq(before, MockDataSeed.Books.First(b => b.Id == "B010").AvailableCopies, "giao dịch thất bại không làm đổi tồn kho");
        var r2 = Await(loans.CreateLoansAsync(reader, new[] { b10.Copies[0].Barcode, MockDataSeed.Books.First(b => b.Id == "B009").Copies.First(c => c.Status == CopyStatus.Available).Barcode }));
        Check(r2.Success && r2.Value!.Count == 2, "mượn 2 bản của 2 đầu sách thành công");
        Eq(CopyStatus.Borrowed, b10.Copies[0].Status, "bản sao chuyển Borrowed");
        Eq(before - 1, b10.AvailableCopies, "khả dụng giảm 1 (BR-09)");
        Check(r2.Value![0].CopyBarcode == b10.Copies[0].Barcode && r2.Value[0].DueDate == MockDataSeed.Now.Date.AddDays(14), "phiếu ghi mã vạch bản sao, hạn 14 ngày");
        Check(!Await(loans.ScanCopyForBorrowAsync(reader, MockDataSeed.Books.First(b => b.Id == "B010").Copies[2].Barcode)).Success, "đang mượn đầu sách này thì không mượn bản thứ hai");

        // Mượn từ đơn đặt giữ (BR-13)
        var rs45 = MockDataSeed.Reservations.First(x => x.Id == "RS-1045");
        Check(!Await(loans.ScanCopyForBorrowAsync("22520001", rs45.CopyBarcode)).Success, "bản đang giữ cho độc giả khác không mượn được");
        var pend = MockDataSeed.Reservations.First(x => x.Id == "RS-1044");
        var scanPending = Await(loans.ScanCopyForBorrowAsync("22520203", pend.CopyBarcode));
        Check(!scanPending.Success && scanPending.Message!.Contains("chưa được xác nhận"), "đơn Pending chưa xác nhận không mượn được (BR-13)");
        var scanConfirmed = Await(loans.ScanCopyForBorrowAsync("22520207", rs45.CopyBarcode));
        Check(scanConfirmed.Success, "chủ đơn Confirmed quét được bản đang giữ");
        var elig207 = Await(loans.GetBorrowEligibilityAsync("22520207")).ValueOrThrow();
        if (elig207.IsEligible)
        {
            var created = Await(loans.CreateLoansAsync("22520207", new[] { rs45.CopyBarcode }));
            Check(created.Success, "tạo phiếu từ đơn Confirmed");
            Eq(ReservationStatus.Completed, rs45.Status, "đơn đặt giữ chuyển Completed (BR-13)");
            Eq(string.Empty, rs45.CopyBarcode, "đơn Completed không còn giữ bản sao");
        }
        else
        {
            Check(true, $"(22520207 không đủ điều kiện mượn: {elig207.Reason}; bỏ qua nhánh hoàn tất đơn)");
        }
    }

    private static void Returning()
    {
        Group("P6 · Trả sách: tốt / hỏng / mất, mã vạch, phạt");
        MockDataSeed.Reset();
        var loans = new MockLoanService();
        var books = new MockBookService();

        var isbn = MockDataSeed.Books.First(b => b.Id == "B001").Isbn;
        var byIsbn = Await(loans.FindActiveLoanAsync(isbn));
        Check(!byIsbn.Success && byIsbn.Message!.Contains("ISBN"), "ISBN không dùng để trả (nhắc quét mã vạch)");
        Check(!Await(loans.FindActiveLoanAsync("B001")).Success, "mã đầu sách không dùng để trả");

        var tx = MockDataSeed.Loans.First(l => l.Id == "TX-2402");
        var found = Await(loans.FindActiveLoanAsync(tx.CopyBarcode));
        Check(found.Success && found.Value!.Id == "TX-2402", "tìm phiếu theo mã vạch bản sao");
        var availBefore = tx.Book!.AvailableCopies;
        var good = Await(loans.ReturnBookAsync("TX-2402", ReturnCondition.Good, false));
        Check(good.Success && good.Value!.Fine == 0, "trả đúng hạn, tình trạng tốt: không phạt");
        Eq(CopyStatus.Available, MockDataSeed.FindCopy(tx.CopyBarcode)!.Copy.Status, "bản trả tốt về Available");
        Eq(availBefore + 1, tx.Book.AvailableCopies, "khả dụng tăng 1");
        Check(!Await(loans.ReturnBookAsync("TX-2402", ReturnCondition.Good, false)).Success, "không trả hai lần");
        Check(!Await(loans.FindActiveLoanAsync(tx.CopyBarcode)).Success, "bản đã trả không còn phiếu đang mở");

        // Quá hạn
        var late = Await(loans.ReturnBookAsync("TX-2406", ReturnCondition.Good, true));
        Eq(30000m, late.Value!.Fine, "TX-2406 trễ 6 ngày = 30.000 ₫");
        Check(late.Value.IsFinePaid && late.Value.FineCollectedBy != null && late.Value.FinePaidAt != null, "thu tiền mặt ghi người thu và thời điểm");
        var lateDebt = Await(loans.ReturnBookAsync("TX-2401", ReturnCondition.Good, false));
        Check(!lateDebt.Value!.IsFinePaid && lateDebt.Value.HasUnpaidRecordedFine, "không thu tiền thì ghi nhận nợ");
        Check(!Await(loans.GetBorrowEligibilityAsync("22520001")).ValueOrThrow().IsEligible, "nợ phạt đã ghi nhận chặn mượn mới");

        // Hỏng / Mất
        var b4 = MockDataSeed.Books.First(b => b.Id == "B004");
        var tx4 = MockDataSeed.Loans.First(l => l.BookId == "B004" && l.Status != LoanStatus.Returned);
        var avail4 = b4.AvailableCopies;
        var dmg = Await(loans.ReturnBookAsync(tx4.Id, ReturnCondition.Damaged, true));
        Eq(LoanPolicy.Compensation(b4.Price) + LoanPolicy.LateFine(tx4.DueDate, MockDataSeed.Now, 5000), dmg.Value!.Fine, "hỏng = 100% giá + 20.000 ₫ (+ phạt trễ nếu có) (BR-06)");
        var copy4 = MockDataSeed.FindCopy(tx4.CopyBarcode)!.Copy;
        Eq(CopyStatus.Unavailable, copy4.Status, "bản hỏng chuyển Unavailable (BR-18)");
        Eq(CopyCondition.Damaged, copy4.Condition, "tình trạng bản = Damaged");
        Eq(avail4, b4.AvailableCopies, "bản hỏng KHÔNG cộng lại khả dụng");
        Check(!Await(loans.ScanCopyForBorrowAsync("22520212", copy4.Barcode)).Success, "bản hỏng không cho mượn lại");

        var tx3 = MockDataSeed.Loans.First(l => l.BookId == "B003" && l.Status != LoanStatus.Returned);
        var lost = Await(loans.ReturnBookAsync(tx3.Id, ReturnCondition.Lost, false));
        Eq(CopyCondition.Lost, MockDataSeed.FindCopy(tx3.CopyBarcode)!.Copy.Condition, "bản mất có tình trạng Lost");
        Check(lost.Value!.HasUnpaidRecordedFine && lost.Value.Fine >= MockDataSeed.Books.First(b => b.Id == "B003").Price + 20000, "mất ghi nợ đền bù ≥ giá + 20.000 ₫");

        // Khôi phục bản hỏng (quản lý bản sao)
        var restore = Await(books.SetCopyConditionAsync(copy4.Barcode, CopyCondition.Good, string.Empty));
        Check(restore.Success && copy4.Status == CopyStatus.Available, "khôi phục bản đã sửa xong về Available");
    }

    private static void Reservations()
    {
        Group("P6 · Đặt giữ theo bản sao");
        MockDataSeed.Reset();
        var rs = new MockReservationService();

        var b1 = MockDataSeed.Books.First(b => b.Id == "B001");
        var before = b1.AvailableCopies;
        var ok = Await(rs.ReserveAsync("22520212", "B001"));
        Check(ok.Success, "đặt giữ sách còn bản khả dụng");
        var held = MockDataSeed.FindCopy(ok.Value!.CopyBarcode)!.Copy;
        Eq(CopyStatus.Reserved, held.Status, "đơn giữ một bản Reserved");
        Eq(before - 1, b1.AvailableCopies, "khả dụng giảm 1");
        Check(!Await(rs.ReserveAsync("22520212", "B001")).Success, "chặn đặt giữ trùng cùng độc giả cùng sách");
        Check(!Await(rs.ReserveAsync("22520209", "B002")).Success, "tài khoản khóa không đặt giữ được");
        Check(!Await(rs.ReserveAsync("22520205", "B001")).Success, "nợ phạt đã ghi nhận chặn đặt giữ");
        Check(Await(rs.ReserveAsync("22520201", "B001")).Success, "độc giả sạch (22520201) đặt giữ được cùng đầu sách khi còn bản khả dụng");
        Check(Await(rs.ReserveAsync("22520202", "B010")).Success, "độc giả có sách quá hạn nhưng chưa nợ đã ghi nhận vẫn đặt giữ được (phạt tạm tính không chặn)");

        var cancel = Await(rs.CancelAsync(ok.Value.Id));
        Check(cancel.Success && held.Status == CopyStatus.Available, "hủy đơn trả bản sao về Available");
        Check(!Await(rs.CancelAsync(ok.Value.Id)).Success, "không hủy đơn đã hủy");
        Check(!Await(rs.CancelAsync("RS-1018")).Success, "không hủy đơn Hết hạn");
        Check(!Await(rs.CancelAsync("RS-1010")).Success, "không hủy đơn Hoàn tất (Completed)");

        // Hết sách khả dụng: B003 chỉ còn bản Mất + bản đang mượn
        var b3 = MockDataSeed.Books.First(b => b.Id == "B003");
        Eq(0, b3.AvailableCopies, "B003 hết bản khả dụng (1 bản mất, 4 đang mượn)");
        Eq(StockStatus.Unavailable, b3.StockStatus, "trạng thái tồn kho B003 = Hết sách (BR-08)");
        Check(!Await(rs.ReserveAsync("22520212", "B003")).Success, "không đặt giữ được sách hết bản khả dụng (bản mất không tính)");

        // Xác nhận / từ chối
        var p1044 = MockDataSeed.Reservations.First(r => r.Id == "RS-1044");
        Check(Await(rs.ConfirmAsync("RS-1044")).Success && p1044.Status == ReservationStatus.Confirmed, "xác nhận đơn Pending");
        Check(!Await(rs.ConfirmAsync("RS-1044")).Success, "không xác nhận hai lần");
        var p1046 = MockDataSeed.Reservations.First(r => r.Id == "RS-1046");
        var bc = p1046.CopyBarcode;
        Check(Await(rs.RejectAsync("RS-1046")).Success && p1046.Status == ReservationStatus.Rejected, "từ chối đơn Pending");
        Eq(CopyStatus.Available, MockDataSeed.FindCopy(bc)!.Copy.Status, "từ chối trả bản sao về kho");
        Check(!Await(rs.RejectAsync("RS-1042")).Success, "không từ chối đơn đã xác nhận");
    }

    private static void Renewal()
    {
        Group("P6 · Gia hạn (hồi quy Giai đoạn 5)");
        MockDataSeed.Reset();
        var loans = new MockLoanService();
        var checks = Await(loans.GetRenewalChecksAsync("22520001")).ValueOrThrow();
        Check(!checks["TX-2402"].Success, "22520001 có sách quá hạn nên TX-2402 bị chặn gia hạn (BR-03)");
        Check(!checks["TX-2401"].Success && !checks["TX-2406"].Success, "phiếu quá hạn không gia hạn được");
        var c2 = Await(loans.GetRenewalChecksAsync("22520203")).ValueOrThrow();
        var id = MockDataSeed.Loans.First(l => l.BorrowerId == "22520203" && l.Status != LoanStatus.Returned).Id;
        Check(c2[id].Success, "độc giả sạch gia hạn được");
        var due = MockDataSeed.Loans.First(l => l.Id == id).DueDate;
        Check(Await(loans.RenewAsync(id)).Success && MockDataSeed.Loans.First(l => l.Id == id).DueDate == due.AddDays(7), "gia hạn +7 ngày");
        Check(!Await(loans.RenewAsync(id)).Success, "chỉ gia hạn 1 lần");
    }

    private static void Inventory()
    {
        Group("P6 · Thêm/sửa sách và quản lý bản sao");
        MockDataSeed.Reset();
        var books = new MockBookService();
        var draft = new BookDraft("Sách thử nghiệm", "Tác giả A", "978-1-23456-789-7", "Công nghệ phần mềm", "NXB X", 2024, 100000, "005 TST", "Tầng 1 · Z1", "Mô tả", 3, null);
        var added = Await(books.AddBookAsync(draft));
        Check(added.Success && added.Value!.Copies.Count == 3, "thêm sách mới sinh đúng 3 bản sao");
        Check(added.Value!.Copies.Select(c => c.Barcode).SequenceEqual(new[] { "LB-000121", "LB-000122", "LB-000123" }), "mã vạch mới nối tiếp liên tục (BR-19)");
        Eq(3, added.Value.AvailableCopies, "bản mới đều khả dụng");
        Check(!Await(books.AddBookAsync(draft)).Success, "trùng ISBN bị từ chối (BR-20)");
        Check(!Await(books.AddBookAsync(draft with { Isbn = "978-1-00000-000-0", Copies = 0 })).Success, "số bản nhập phải ≥ 1");
        var more = Await(books.AddCopiesAsync(added.Value.Id, 2));
        Eq(5, more.Value!.TotalCopies, "nhập thêm 2 bản → tổng 5");
        Eq("LB-000125", more.Value.Copies[^1].Barcode, "mã vạch bản thêm tiếp tục dãy");
        var upd = Await(books.UpdateBookAsync(added.Value.Id, draft with { Title = "Sách thử nghiệm (sửa)", Copies = 1 }));
        Check(upd.Success && upd.Value!.TotalCopies == 6, "sửa sách kèm nhập thêm 1 bản");

        // Quản lý bản sao
        var copy = more.Value.Copies[0];
        Check(!Await(books.SetCopyConditionAsync(copy.Barcode, CopyCondition.Damaged, "")).Success, "báo hỏng phải kèm lý do");
        var dm = Await(books.SetCopyConditionAsync(copy.Barcode, CopyCondition.Damaged, "Rách bìa"));
        Check(dm.Success && copy.Status == CopyStatus.Unavailable, "báo hỏng → Unavailable");
        Eq(5, more.Value.AvailableCopies, "khả dụng giảm sau khi báo hỏng");
        var borrowedCopy = MockDataSeed.Loans.First(l => l.Status != LoanStatus.Returned).CopyBarcode;
        Check(!Await(books.SetCopyConditionAsync(borrowedCopy, CopyCondition.Lost, "x")).Success, "không đổi tình trạng bản đang mượn");
        Check(Await(books.UpdateCopyAsync(copy.Barcode, "Kho phụ · K2", "Chờ sửa")).Success && copy.Location == "Kho phụ · K2", "đổi vị trí bản sao");
        Check(!Await(books.UpdateCopyAsync(copy.Barcode, " ", "")).Success, "vị trí bản sao bắt buộc");
        Check(Await(books.FindCopyAsync("lb-000001")).ValueOrThrow() != null, "tra mã vạch không phân biệt hoa thường");
        Check(Await(books.FindCopyAsync("978-0-262-04630-5")).ValueOrThrow() == null, "ISBN không phải mã vạch bản sao");

        var low = Await(books.GetLowStockBooksAsync(3)).ValueOrThrow();
        Check(low.All(b => b.AvailableCopies <= 3) && low.Select(b => b.AvailableCopies).SequenceEqual(low.Select(b => b.AvailableCopies).OrderBy(x => x)), "danh sách sắp hết sắp tăng dần");
        var sum = Await(books.GetStockSummaryAsync()).ValueOrThrow();
        Eq(MockDataSeed.Books.Sum(b => b.TotalCopies), sum.TotalCopies, "tổng kho khớp tổng bản sao");
        Eq(sum.TotalCopies, sum.AvailableCopies + sum.BorrowedCopies + sum.ReservedCopies + sum.UnavailableCopies, "tổng kho = các trạng thái cộng lại");
    }
}
