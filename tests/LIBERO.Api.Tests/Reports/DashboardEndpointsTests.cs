using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LIBERO.Api.Data;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Persistence;
using LIBERO.Api.Tests.Domain;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Books;
using LIBERO.Contracts.Dashboard;
using LIBERO.Contracts.Loans;
using LIBERO.Contracts.Reservations;
using LIBERO.Contracts.Users;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace LIBERO.Api.Tests.Reports;

[Collection(PostgresFixture.CollectionName)]
public class DashboardEndpointsTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private string _connectionString = null!;
    private PostgresApiFactory _factory = null!;
    private int _readerId;
    private int _otherReaderId;
    private int _librarianId;
    private int _adminId;

    public async Task InitializeAsync()
    {
        _connectionString = await postgres.CreateMigratedDatabaseAsync();
        _factory = new PostgresApiFactory(_connectionString);

        await using var db = NewDb();
        var reader = Seed.NewUser(UserRole.Reader);
        var other = Seed.NewUser(UserRole.Reader);
        var librarian = Seed.NewUser(UserRole.Librarian);
        var admin = Seed.NewUser(UserRole.Admin);
        var lockedUser = Seed.NewUser(UserRole.Reader);
        lockedUser.Status = UserStatus.Locked;
        lockedUser.LockReason = "Kiểm thử khóa";
        lockedUser.LockedAt = DateTimeOffset.UtcNow;

        db.Users.AddRange(reader, other, librarian, admin, lockedUser);
        await db.SaveChangesAsync();

        _readerId = IdConversion.ToContract(reader.UserId);
        _otherReaderId = IdConversion.ToContract(other.UserId);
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
    public async Task BE_307_ReaderDashboard_ReturnsOnlyReaderSection_AndMatchesDbData()
    {
        var now = VnTime.At(2026, 6, 15, 10, 0);

        await using (var db = NewDb())
        {
            db.SystemConfigs.Add(new SystemConfig
            {
                ConfigKey = "MaxBooks",
                ConfigValue = "7"
            });

            var (b1, c1) = await Seed.AddBookWithCopiesAsync(db, copies: 4);
            var (b2, c2) = await Seed.AddBookWithCopiesAsync(db, copies: 3);
            var (bInactive, _) = await Seed.AddBookWithCopiesAsync(db, copies: 1);
            b1.CreatedAt = now.AddDays(-2);
            b2.CreatedAt = now.AddDays(-1);
            bInactive.CreatedAt = now;
            bInactive.IsActive = false;

            // Đang mượn: 2 phiếu (1 sắp hết hạn trước, 1 xa hơn), 1 phiếu đã trả
            var loanLater = new Loan
            {
                UserId = _readerId,
                BookCopyId = c1[0].BookCopyId,
                BorrowDate = now.AddDays(-1),
                DueDate = now.AddDays(5),
                Status = LoanStatus.Borrowed
            };
            var loanSoon = new Loan
            {
                UserId = _readerId,
                BookCopyId = c2[0].BookCopyId,
                BorrowDate = now.AddDays(-10),
                DueDate = now.AddDays(1),
                Status = LoanStatus.Borrowed
            };
            var returnedWithUnpaidFine = new Loan
            {
                UserId = _readerId,
                BookCopyId = c1[1].BookCopyId,
                BorrowDate = now.AddDays(-20),
                DueDate = now.AddDays(-10),
                ReturnDate = now.AddDays(-5),
                ReturnCondition = ReturnCondition.Good,
                Status = LoanStatus.Returned
            };
            var otherReaderLoan = new Loan
            {
                UserId = _otherReaderId,
                BookCopyId = c2[1].BookCopyId,
                BorrowDate = now.AddDays(-2),
                DueDate = now.AddDays(3),
                Status = LoanStatus.Borrowed
            };
            db.Loans.AddRange(loanLater, loanSoon, returnedWithUnpaidFine, otherReaderLoan);

            // Đặt giữ: 1 Pending còn hạn của reader, 1 Confirmed đã hết hạn nhưng job chưa quét, 1 Pending của người khác
            db.Reservations.AddRange(
                new Reservation
                {
                    UserId = _readerId,
                    BookId = b1.BookId,
                    BookCopyId = c1[2].BookCopyId,
                    ReservedAt = now.AddHours(-2),
                    ExpirationDate = now.AddHours(20),
                    Status = ReservationStatus.Pending
                },
                new Reservation
                {
                    UserId = _readerId,
                    BookId = b2.BookId,
                    BookCopyId = c2[2].BookCopyId,
                    ReservedAt = now.AddDays(-5),
                    ExpirationDate = now.AddHours(-1),
                    Status = ReservationStatus.Confirmed,
                    ConfirmedAt = now.AddDays(-4),
                    ConfirmedBy = _librarianId
                },
                new Reservation
                {
                    UserId = _otherReaderId,
                    BookId = b1.BookId,
                    BookCopyId = c1[3].BookCopyId,
                    ReservedAt = now.AddHours(-1),
                    ExpirationDate = now.AddHours(24),
                    Status = ReservationStatus.Pending
                });

            await db.SaveChangesAsync();

            db.Fines.AddRange(
                new Fine
                {
                    LoanId = returnedWithUnpaidFine.LoanId,
                    FineType = FineType.Overdue,
                    OverdueDays = 5,
                    Amount = 25_000m,
                    Reason = "Quá hạn 5 ngày",
                    Status = FineStatus.Unpaid,
                    AssessedAt = now.AddDays(-5)
                },
                new Fine
                {
                    LoanId = returnedWithUnpaidFine.LoanId,
                    FineType = FineType.Damaged,
                    OverdueDays = 0,
                    Amount = 50_000m,
                    Reason = "Đã thu trước đó",
                    Status = FineStatus.Paid,
                    AssessedAt = now.AddDays(-5),
                    PaidAt = now.AddDays(-4),
                    PaymentMethod = "Cash"
                });
            await db.SaveChangesAsync();
        }

        using var client = CreateTimedClient(now, UserRole.Reader, _readerId);
        var response = await client.GetAsync("/api/dashboard");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dto = (await response.Content.ReadFromJsonAsync<DashboardDto>(Web))!;

        Assert.Equal(UserRole.Reader, dto.Role);
        Assert.NotNull(dto.Reader);
        Assert.Null(dto.Librarian);
        Assert.Null(dto.Admin);

        var r = dto.Reader!;
        Assert.Equal(2, r.ActiveLoanCount);
        Assert.Equal(7, r.MaxLoans);
        Assert.Equal(1, r.ActiveReservationCount);
        Assert.Equal(25_000m, r.UnpaidFineAmount);

        Assert.Equal(2, r.DueSoonLoans.Count);
        Assert.True(r.DueSoonLoans[0].DueDate <= r.DueSoonLoans[1].DueDate);

        Assert.Equal(2, r.NewArrivals.Count); // Đầu sách IsActive=false bị loại
        Assert.True(r.NewArrivals[0].BookId != r.NewArrivals[1].BookId);
    }

    [Fact]
    public async Task BE_307_LibrarianDashboard_UsesVnDayBoundaries_AndIncludesUnmarkedOverdueAndLowStock()
    {
        // Hôm nay theo giờ Việt Nam: 2026-06-15 [00:00..24:00) VN = [2026-06-14 17:00Z .. 2026-06-15 17:00Z)
        var now = VnTime.At(2026, 6, 15, 10, 0);

        int low1Id;
        int low0Id;
        await using (var db = NewDb())
        {
            var (low1, copiesLow1) = await Seed.AddBookWithCopiesAsync(db, copies: 3);
            low1.Title = "A Sắp hết";
            low1.AvailableCopies = 1;
            low1Id = IdConversion.ToContract(low1.BookId);

            var (low0, copiesLow0) = await Seed.AddBookWithCopiesAsync(db, copies: 2);
            low0.Title = "B Hết kho";
            low0.AvailableCopies = 0;
            low0Id = IdConversion.ToContract(low0.BookId);

            var (high, copiesHigh) = await Seed.AddBookWithCopiesAsync(db, copies: 4); // AvailableCopies = 4 > 3 (không hiện)

            var (inactiveLow, _) = await Seed.AddBookWithCopiesAsync(db, copies: 1);
            inactiveLow.IsActive = false;

            // Mượn trong hôm nay (00:30 VN) và trả trong hôm nay (08:00 VN)
            db.Loans.AddRange(
                new Loan
                {
                    UserId = _readerId,
                    BookCopyId = copiesLow1[0].BookCopyId,
                    BorrowDate = VnTime.At(2026, 6, 15, 0, 30),
                    DueDate = VnTime.At(2026, 6, 29, 0, 30),
                    Status = LoanStatus.Borrowed
                },
                new Loan
                {
                    UserId = _readerId,
                    BookCopyId = copiesLow1[1].BookCopyId,
                    BorrowDate = VnTime.At(2026, 6, 14, 23, 59), // hôm qua VN
                    DueDate = VnTime.At(2026, 6, 28, 23, 59),
                    ReturnDate = VnTime.At(2026, 6, 15, 8, 0),   // trả hôm nay VN
                    ReturnCondition = ReturnCondition.Good,
                    Status = LoanStatus.Returned
                },
                // Quá hạn chưa được job đánh dấu (BR-17: DueDate 23:59 hôm qua VN)
                new Loan
                {
                    UserId = _readerId,
                    BookCopyId = copiesLow0[0].BookCopyId,
                    BorrowDate = VnTime.At(2026, 6, 1, 9, 0),
                    DueDate = VnTime.At(2026, 6, 14, 23, 59),
                    Status = LoanStatus.Borrowed
                },
                // Đã đánh dấu Overdue
                new Loan
                {
                    UserId = _otherReaderId,
                    BookCopyId = copiesLow0[1].BookCopyId,
                    BorrowDate = VnTime.At(2026, 6, 1, 9, 0),
                    DueDate = VnTime.At(2026, 6, 10, 9, 0),
                    Status = LoanStatus.Overdue
                },
                // Hạn trả hôm nay (00:05 VN) → chưa quá hạn
                new Loan
                {
                    UserId = _otherReaderId,
                    BookCopyId = copiesHigh[0].BookCopyId,
                    BorrowDate = VnTime.At(2026, 6, 1, 9, 0),
                    DueDate = VnTime.At(2026, 6, 15, 0, 5),
                    Status = LoanStatus.Borrowed
                });

            // 1 Pending + 1 Confirmed (PendingReservationCount chỉ tính Pending)
            var rPending = Seed.NewReservation(_readerId, low1.BookId, copiesLow1[2].BookCopyId, now.AddHours(-1));
            var rConfirmed = Seed.NewReservation(_otherReaderId, high.BookId, copiesHigh[1].BookCopyId, now.AddHours(-2));
            rConfirmed.Status = ReservationStatus.Confirmed;
            rConfirmed.ConfirmedAt = now.AddHours(-1);
            rConfirmed.ConfirmedBy = _librarianId;
            db.Reservations.AddRange(rPending, rConfirmed);

            await db.SaveChangesAsync();
        }

        using var client = CreateTimedClient(now, UserRole.Librarian, _librarianId);
        var response = await client.GetAsync("/api/dashboard");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dto = (await response.Content.ReadFromJsonAsync<DashboardDto>(Web))!;

        Assert.Equal(UserRole.Librarian, dto.Role);
        Assert.Null(dto.Reader);
        Assert.NotNull(dto.Librarian);
        Assert.Null(dto.Admin);

        var lib = dto.Librarian!;
        Assert.Equal(1, lib.BorrowsToday);
        Assert.Equal(1, lib.ReturnsToday);
        Assert.Equal(1, lib.PendingReservationCount);
        Assert.Single(lib.PendingReservations);
        Assert.Equal(2, lib.OverdueLoanCount);
        Assert.Equal([low0Id, low1Id], lib.LowStockBooks.Select(b => b.BookId).ToArray());
    }

    [Fact]
    public async Task BE_307_AdminDashboard_ReturnsUsersMonthlyTrendAndRecentAuditLogs()
    {
        var now = VnTime.At(2026, 6, 15, 10, 0);

        await using (var db = NewDb())
        {
            var (book, copies) = await Seed.AddBookWithCopiesAsync(db, copies: 3);

            // Tháng 6/2026 VN: 2026-05-31 17:00 UTC = 00:00 01/06 giờ VN
            var returnedThisMonth = new Loan
            {
                UserId = _readerId,
                BookCopyId = copies[0].BookCopyId,
                BorrowDate = VnTime.At(2026, 6, 1, 0, 5),
                DueDate = VnTime.At(2026, 6, 10, 0, 5),
                ReturnDate = VnTime.At(2026, 6, 12, 9, 0),
                ReturnCondition = ReturnCondition.Good,
                Status = LoanStatus.Returned
            };
            // Tháng 5/2026 VN: 23:55 ngày 31/05 giờ VN
            var returnedLastMonth = new Loan
            {
                UserId = _otherReaderId,
                BookCopyId = copies[1].BookCopyId,
                BorrowDate = VnTime.At(2026, 5, 31, 23, 55),
                DueDate = VnTime.At(2026, 6, 7, 23, 55),
                ReturnDate = VnTime.At(2026, 5, 31, 23, 59),
                ReturnCondition = ReturnCondition.Good,
                Status = LoanStatus.Returned
            };
            db.Loans.AddRange(returnedThisMonth, returnedLastMonth);
            await db.SaveChangesAsync();

            db.Fines.AddRange(
                new Fine
                {
                    LoanId = returnedThisMonth.LoanId,
                    FineType = FineType.Overdue,
                    OverdueDays = 2,
                    Amount = 15_000m,
                    Reason = "Thu tháng này",
                    Status = FineStatus.Paid,
                    AssessedAt = VnTime.At(2026, 6, 12, 9, 0),
                    PaidAt = VnTime.At(2026, 6, 12, 9, 5),
                    PaymentMethod = "Cash"
                },
                new Fine
                {
                    LoanId = returnedLastMonth.LoanId,
                    FineType = FineType.Overdue,
                    OverdueDays = 1,
                    Amount = 20_000m,
                    Reason = "Thu tháng trước",
                    Status = FineStatus.Paid,
                    AssessedAt = VnTime.At(2026, 5, 31, 23, 59),
                    PaidAt = VnTime.At(2026, 5, 31, 23, 59),
                    PaymentMethod = "Cash"
                });

            for (var i = 1; i <= 6; i++)
            {
                db.AuditLogs.Add(new AuditLog
                {
                    UserId = _adminId,
                    Action = $"Hành động {i}",
                    EntityType = "SystemConfig",
                    EntityId = i.ToString(),
                    Details = "{}",
                    CreatedAt = now.AddMinutes(-10 + i)
                });
            }

            await db.SaveChangesAsync();
        }

        using var client = CreateTimedClient(now, UserRole.Admin, _adminId);
        var response = await client.GetAsync("/api/dashboard");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dto = (await response.Content.ReadFromJsonAsync<DashboardDto>(Web))!;

        Assert.Equal(UserRole.Admin, dto.Role);
        Assert.Null(dto.Reader);
        Assert.Null(dto.Librarian);
        Assert.NotNull(dto.Admin);

        var admin = dto.Admin!;
        Assert.Equal(5, admin.UserCount);
        Assert.Equal(1, admin.LockedUserCount);
        Assert.Equal(15_000m, admin.FinesCollectedThisMonth);
        Assert.Equal(1, admin.BorrowsThisMonth);

        Assert.Equal(6, admin.MonthlyTrend.Count);
        Assert.Equal((2026, 5, 1, 1), (admin.MonthlyTrend[4].Year, admin.MonthlyTrend[4].Month, admin.MonthlyTrend[4].BorrowedCount, admin.MonthlyTrend[4].ReturnedCount));
        Assert.Equal((2026, 6, 1, 1), (admin.MonthlyTrend[5].Year, admin.MonthlyTrend[5].Month, admin.MonthlyTrend[5].BorrowedCount, admin.MonthlyTrend[5].ReturnedCount));

        Assert.Equal(5, admin.RecentActivity.Count);
        Assert.Equal("Hành động 6", admin.RecentActivity[0].Action);
    }
}

