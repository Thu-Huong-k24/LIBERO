using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LIBERO.Api.Data;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Persistence;
using LIBERO.Api.Tests.Domain;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Loans;
using LIBERO.Contracts.Reports;
using LIBERO.Contracts.Users;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace LIBERO.Api.Tests.Reports;

[Collection(PostgresFixture.CollectionName)]
public class ReportSummaryEndpointsTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private string _connectionString = null!;
    private PostgresApiFactory _factory = null!;
    private int _readerId;
    private int _librarianId;
    private int _adminId;

    public async Task InitializeAsync()
    {
        _connectionString = await postgres.CreateMigratedDatabaseAsync();
        _factory = new PostgresApiFactory(_connectionString);

        await using var db = NewDb();
        var reader = Seed.NewUser(UserRole.Reader);
        var librarian = Seed.NewUser(UserRole.Librarian);
        var admin = Seed.NewUser(UserRole.Admin);
        db.Users.AddRange(reader, librarian, admin);
        await db.SaveChangesAsync();

        _readerId = IdConversion.ToContract(reader.UserId);
        _librarianId = IdConversion.ToContract(librarian.UserId);
        _adminId = IdConversion.ToContract(admin.UserId);
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private LiberoDbContext NewDb() => PostgresFixture.NewContext(_connectionString);

    private HttpClient CreateTimedClient(DateTimeOffset now, UserRole role, int userId)
        => _factory.WithWebHostBuilder(b =>
            b.ConfigureTestServices(s =>
            {
                s.RemoveAll<TimeProvider>();
                s.AddSingleton<TimeProvider>(new FakeTimeProvider(now));
            }))
            .CreateClient()
            .AsRole(role, userId);

    [Fact]
    public async Task BE_307_UC_14_E1_EmptyPeriod_ReturnsZeroKpisAndEmptyLists()
    {
        var now = VnTime.At(2026, 6, 15, 10, 0);
        using var client = CreateTimedClient(now, UserRole.Librarian, _librarianId);

        var response = await client.GetAsync("/api/reports/summary?range=Last6Months");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dto = (await response.Content.ReadFromJsonAsync<ReportSummaryDto>(Web))!;

        Assert.Equal(ReportRange.Last6Months, dto.Range);
        Assert.Equal(0m, dto.Borrows.Current);
        Assert.Equal(0m, dto.Borrows.Previous);
        Assert.Equal(0m, dto.OverdueBooks.Current);
        Assert.Equal(0m, dto.FineRevenue.Current);
        Assert.Empty(dto.BorrowReturnTrend);
        Assert.Empty(dto.TopBooks);
        Assert.Empty(dto.OverdueLoans);
        Assert.Empty(dto.FineRevenueTrend);
    }

    [Fact]
    public async Task BE_307_InvalidRange_Returns400ValidationFailed()
    {
        using var client = _factory.CreateClient().AsRole(UserRole.Admin, _adminId);

        var response = await client.GetAsync("/api/reports/summary?range=99");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = (await response.Content.ReadFromJsonAsync<ApiError>(Web))!;
        Assert.Equal(ApiErrorCodes.ValidationFailed, error.Code);
        Assert.True(error.FieldErrors!.ContainsKey(nameof(ReportSummaryQuery.Range)));
    }

    [Fact]
    public async Task BE_307_D_14_Last3Months_ComputesKpisVsPrevious_Trends_TopBooks_AndOverdueLoans()
    {
        // Hiện tại: 15/06/2026 VN → Last3Months = [04/2026, 05/2026, 06/2026]; kỳ trước = [01/2026, 02/2026, 03/2026].
        var now = VnTime.At(2026, 6, 15, 10, 0);

        var topBookIds = new int[5];
        int openOverdueEarlyId;
        int openOverdueLateId;

        await using (var db = NewDb())
        {
            var books = new List<(Book Book, List<BookCopy> Copies)>();
            for (var i = 0; i < 6; i++)
            {
                var created = await Seed.AddBookWithCopiesAsync(db, copies: 3);
                created.Book.Title = $"Sách Top {i + 1}";
                books.Add(created);
            }
            await db.SaveChangesAsync();

            for (var i = 0; i < 5; i++)
                topBookIds[i] = IdConversion.ToContract(books[i].Book.BookId);

            // Tạo lượt mượn trong kỳ hiện tại: sách 0..4 có 6..2 lượt; sách 5 có 1 lượt (ngoài Top 5).
            var currentLoansToFine = new List<Loan>();
            for (var bookIdx = 0; bookIdx < 6; bookIdx++)
            {
                var borrowCount = 6 - bookIdx;
                for (var k = 0; k < borrowCount; k++)
                {
                    var isLastOfBook = k == borrowCount - 1;
                    // Sách 0 và sách 1 có 1 phiếu chưa trả quá hạn; các phiếu còn lại đã trả.
                    if (isLastOfBook && bookIdx == 0)
                    {
                        var openEarly = new Loan
                        {
                            UserId = _readerId,
                            BookCopyId = books[bookIdx].Copies[0].BookCopyId,
                            BorrowDate = VnTime.At(2026, 5, 25, 10, 0),
                            DueDate = VnTime.At(2026, 6, 1, 10, 0), // trễ 14 ngày
                            Status = LoanStatus.Overdue
                        };
                        db.Loans.Add(openEarly);
                        currentLoansToFine.Add(openEarly);
                    }
                    else if (isLastOfBook && bookIdx == 1)
                    {
                        var openLate = new Loan
                        {
                            UserId = _readerId,
                            BookCopyId = books[bookIdx].Copies[0].BookCopyId,
                            BorrowDate = VnTime.At(2026, 6, 1, 0, 10), // 01/06 giờ VN (31/05 17:10 UTC)
                            DueDate = VnTime.At(2026, 6, 10, 10, 0),   // trễ 5 ngày, chưa chạy job đánh dấu
                            Status = LoanStatus.Borrowed
                        };
                        db.Loans.Add(openLate);
                        currentLoansToFine.Add(openLate);
                    }
                    else
                    {
                        var returnedLoan = new Loan
                        {
                            UserId = _readerId,
                            BookCopyId = books[bookIdx].Copies[1].BookCopyId,
                            BorrowDate = VnTime.At(2026, 4, 10 + k, 9, 0),
                            DueDate = VnTime.At(2026, 4, 24 + k, 9, 0),
                            ReturnDate = VnTime.At(2026, 5, 2, 10, 0),
                            ReturnCondition = ReturnCondition.Good,
                            Status = LoanStatus.Returned
                        };
                        db.Loans.Add(returnedLoan);
                        currentLoansToFine.Add(returnedLoan);
                    }
                }
            }

            // Kỳ trước (02/2026): 2 lượt mượn (1 trả trễ) + 1 khoản phạt Paid
            var prevOverdueLoan = new Loan
            {
                UserId = _readerId,
                BookCopyId = books[5].Copies[2].BookCopyId,
                BorrowDate = VnTime.At(2026, 2, 1, 9, 0),
                DueDate = VnTime.At(2026, 2, 10, 9, 0),
                ReturnDate = VnTime.At(2026, 2, 12, 9, 0),
                ReturnCondition = ReturnCondition.Good,
                Status = LoanStatus.Returned
            };
            var prevNormalLoan = new Loan
            {
                UserId = _readerId,
                BookCopyId = books[4].Copies[2].BookCopyId,
                BorrowDate = VnTime.At(2026, 3, 5, 9, 0),
                DueDate = VnTime.At(2026, 3, 19, 9, 0),
                ReturnDate = VnTime.At(2026, 3, 18, 9, 0),
                ReturnCondition = ReturnCondition.Good,
                Status = LoanStatus.Returned
            };
            // Trước cả kỳ trước (12/2025): bị loại khỏi cả Current lẫn Previous của Last3Months
            var ancientLoan = new Loan
            {
                UserId = _readerId,
                BookCopyId = books[3].Copies[2].BookCopyId,
                BorrowDate = VnTime.At(2025, 12, 10, 9, 0),
                DueDate = VnTime.At(2025, 12, 24, 9, 0),
                ReturnDate = VnTime.At(2025, 12, 20, 9, 0),
                ReturnCondition = ReturnCondition.Good,
                Status = LoanStatus.Returned
            };
            db.Loans.AddRange(prevOverdueLoan, prevNormalLoan, ancientLoan);
            await db.SaveChangesAsync();

            openOverdueEarlyId = IdConversion.ToContract(currentLoansToFine.Single(l => l.Status == LoanStatus.Overdue).LoanId);
            openOverdueLateId = IdConversion.ToContract(currentLoansToFine.Single(l => l.Status == LoanStatus.Borrowed).LoanId);

            // Khoản phạt: 1 Paid tháng 5 (10k), 1 Paid tháng 6 (20k), 1 Unpaid tháng 6 (50k - không tính doanh thu), 1 Paid kỳ trước (7k)
            db.Fines.AddRange(
                new Fine
                {
                    LoanId = currentLoansToFine[0].LoanId,
                    FineType = FineType.Overdue,
                    OverdueDays = 2,
                    Amount = 10_000m,
                    Reason = "Trả trễ tháng 5",
                    Status = FineStatus.Paid,
                    AssessedAt = VnTime.At(2026, 5, 2, 10, 0),
                    PaidAt = VnTime.At(2026, 5, 3, 10, 0),
                    PaymentMethod = "Cash"
                },
                new Fine
                {
                    LoanId = currentLoansToFine[1].LoanId,
                    FineType = FineType.Overdue,
                    OverdueDays = 4,
                    Amount = 20_000m,
                    Reason = "Thu tháng 6",
                    Status = FineStatus.Paid,
                    AssessedAt = VnTime.At(2026, 6, 2, 10, 0),
                    PaidAt = VnTime.At(2026, 6, 2, 11, 0),
                    PaymentMethod = "Cash"
                },
                new Fine
                {
                    LoanId = currentLoansToFine[2].LoanId,
                    FineType = FineType.Damaged,
                    OverdueDays = 0,
                    Amount = 50_000m,
                    Reason = "Chưa thu không tính doanh thu",
                    Status = FineStatus.Unpaid,
                    AssessedAt = VnTime.At(2026, 6, 4, 10, 0)
                },
                new Fine
                {
                    LoanId = prevOverdueLoan.LoanId,
                    FineType = FineType.Overdue,
                    OverdueDays = 2,
                    Amount = 7_000m,
                    Reason = "Thu kỳ trước",
                    Status = FineStatus.Paid,
                    AssessedAt = VnTime.At(2026, 2, 12, 9, 0),
                    PaidAt = VnTime.At(2026, 2, 12, 9, 0),
                    PaymentMethod = "Cash"
                });
            await db.SaveChangesAsync();
        }

        // Tổng lượt mượn kỳ hiện tại = 6 + 5 + 4 + 3 + 2 + 1 = 21; trong đó 19 trả ở 05/2026 và 2 đang mở quá hạn.
        // Lưu ý: các phiếu trả ở 05/2026 có DueDate ở 04/2026 < ReturnDate (05/2026) cũng tính vào OverdueBooks (19 trả trễ + 2 mở = 21? Kiểm thực tế: 19 phiếu có DueDate 24..28/04 nhưng ReturnDate 02/05 → tất cả đều trả trễ!).
        using var client = CreateTimedClient(now, UserRole.Admin, _adminId);
        var response = await client.GetAsync("/api/reports/summary?range=Last3Months");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dto = (await response.Content.ReadFromJsonAsync<ReportSummaryDto>(Web))!;

        Assert.Equal(ReportRange.Last3Months, dto.Range);
        Assert.Equal(21m, dto.Borrows.Current);
        Assert.Equal(2m, dto.Borrows.Previous);
        Assert.Equal(21m, dto.OverdueBooks.Current);
        Assert.Equal(1m, dto.OverdueBooks.Previous);
        Assert.Equal(30_000m, dto.FineRevenue.Current);
        Assert.Equal(7_000m, dto.FineRevenue.Previous);

        Assert.Equal(3, dto.BorrowReturnTrend.Count);
        Assert.Equal((2026, 4, 19, 0), (dto.BorrowReturnTrend[0].Year, dto.BorrowReturnTrend[0].Month, dto.BorrowReturnTrend[0].BorrowedCount, dto.BorrowReturnTrend[0].ReturnedCount));
        Assert.Equal((2026, 5, 1, 19), (dto.BorrowReturnTrend[1].Year, dto.BorrowReturnTrend[1].Month, dto.BorrowReturnTrend[1].BorrowedCount, dto.BorrowReturnTrend[1].ReturnedCount));
        Assert.Equal((2026, 6, 1, 0), (dto.BorrowReturnTrend[2].Year, dto.BorrowReturnTrend[2].Month, dto.BorrowReturnTrend[2].BorrowedCount, dto.BorrowReturnTrend[2].ReturnedCount));

        Assert.Equal(5, dto.TopBooks.Count);
        Assert.Equal(topBookIds, dto.TopBooks.Select(b => b.BookId).ToArray());
        Assert.Equal([6, 5, 4, 3, 2], dto.TopBooks.Select(b => b.BorrowCount).ToArray());
        Assert.All(dto.TopBooks, b => Assert.False(string.IsNullOrWhiteSpace(b.AuthorName)));

        Assert.Equal([openOverdueEarlyId, openOverdueLateId], dto.OverdueLoans.Select(l => l.LoanId).ToArray());
        Assert.Equal(14, dto.OverdueLoans[0].OverdueDays);
        Assert.Equal(5, dto.OverdueLoans[1].OverdueDays);

        Assert.Equal([0m, 10_000m, 20_000m], dto.FineRevenueTrend.Select(f => f.Amount).ToArray());
    }

    [Theory]
    [InlineData(UserRole.Librarian, ReportRange.Last3Months, 3)]
    [InlineData(UserRole.Admin, ReportRange.ThisYear, 6)]
    public async Task BE_307_LibrarianAndAdmin_CanQuerySupportedRanges(UserRole role, ReportRange range, int expectedMonths)
    {
        var now = VnTime.At(2026, 6, 15, 10, 0);
        await using (var db = NewDb())
        {
            var (_, copies) = await Seed.AddBookWithCopiesAsync(db, copies: 1);
            db.Loans.Add(new Loan
            {
                UserId = _readerId,
                BookCopyId = copies[0].BookCopyId,
                BorrowDate = VnTime.At(2026, 6, 1, 9, 0),
                DueDate = VnTime.At(2026, 6, 15, 9, 0),
                Status = LoanStatus.Borrowed
            });
            await db.SaveChangesAsync();
        }

        var userId = role == UserRole.Librarian ? _librarianId : _adminId;
        using var client = CreateTimedClient(now, role, userId);

        var response = await client.GetAsync($"/api/reports/summary?range={range}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dto = (await response.Content.ReadFromJsonAsync<ReportSummaryDto>(Web))!;
        Assert.Equal(range, dto.Range);
        Assert.Equal(expectedMonths, dto.BorrowReturnTrend.Count);
        Assert.Equal(expectedMonths, dto.FineRevenueTrend.Count);
    }
}

