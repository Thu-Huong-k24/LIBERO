using LIBERO.Api.Auditing;
using LIBERO.Api.Catalog;
using LIBERO.Api.Data;
using LIBERO.Api.Domain;
using LIBERO.Api.Loans;
using LIBERO.Api.Persistence;
using LIBERO.Api.Reservations;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Dashboard;
using LIBERO.Contracts.Loans;
using LIBERO.Contracts.Reservations;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;

namespace LIBERO.Api.Reports;

public interface IDashboardService
{
    /// <summary>CONTRACT_MAPPING #39: trả đúng một nhánh dữ liệu khớp vai trò trong JWT.</summary>
    Task<DashboardDto> GetAsync(int userId, UserRole role, CancellationToken ct = default);
}

/// <summary>Tổng hợp số liệu dashboard theo vai trò (FR-LOAN-04, FR-RPT-01, FR-RPT-02).</summary>
public sealed class DashboardService(
    LiberoDbContext db,
    IBusinessParametersProvider parametersProvider,
    LoanQueries loanQueries,
    ReservationQueries reservationQueries,
    IAuditLogQueries auditLogQueries,
    TimeProvider clock) : IDashboardService
{
    private const int DueSoonLimit = 5;
    private const int NewArrivalsLimit = 6;
    private const int PendingReservationsLimit = 5;
    private const int LowStockLimit = 10;
    private const int LowStockThreshold = 3; // BR-08: Limited khi 1 <= N <= 3 (và N = 0 hết kho)
    private const int AdminTrendMonths = 6;
    private const int RecentActivityLimit = 5;

    public async Task<DashboardDto> GetAsync(int userId, UserRole role, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        return role switch
        {
            UserRole.Reader => new DashboardDto
            {
                Role = role,
                Reader = await BuildReaderAsync(userId, now, ct)
            },
            UserRole.Librarian => new DashboardDto
            {
                Role = role,
                Librarian = await BuildLibrarianAsync(now, ct)
            },
            UserRole.Admin => new DashboardDto
            {
                Role = role,
                Admin = await BuildAdminAsync(now, ct)
            },
            _ => throw new ArgumentOutOfRangeException(nameof(role), role, "Vai trò người dùng không hợp lệ.")
        };
    }

    private async Task<ReaderDashboardDto> BuildReaderAsync(int userId, DateTimeOffset now, CancellationToken ct)
    {
        var dbUserId = IdConversion.ToDb(userId);
        var activeLoanCount = await db.Loans
            .AsNoTracking()
            .CountAsync(l => l.UserId == dbUserId && l.Status != LoanStatus.Returned, ct);

        var maxLoans = (await parametersProvider.GetAsync(ct)).MaxBooks;

        var activeReservationCount = await db.Reservations
            .AsNoTracking()
            .CountAsync(r => r.UserId == dbUserId
                && (r.Status == ReservationStatus.Pending || r.Status == ReservationStatus.Confirmed)
                && r.ExpirationDate >= now, ct);

        var unpaidFineAmount = await db.Fines
            .AsNoTracking()
            .Where(f => f.Loan!.UserId == dbUserId && f.Status == FineStatus.Unpaid)
            .SumAsync(f => (decimal?)f.Amount, ct) ?? 0m;

        var dueSoonIds = await db.Loans
            .AsNoTracking()
            .Where(l => l.UserId == dbUserId && l.Status != LoanStatus.Returned)
            .OrderBy(l => l.DueDate)
            .ThenBy(l => l.LoanId)
            .Take(DueSoonLimit)
            .Select(l => l.LoanId)
            .ToListAsync(ct);

        var dueSoonLoans = await loanQueries.GetByIdsAsync(dueSoonIds.Select(IdConversion.ToContract).ToList(), ct);

        var newArrivals = await BookSummaryProjection.ProjectBookSummariesAsync(
            db.Books
                .AsNoTracking()
                .Where(b => b.IsActive)
                .OrderByDescending(b => b.CreatedAt)
                .ThenByDescending(b => b.BookId)
                .Take(NewArrivalsLimit),
            ct);

        return new ReaderDashboardDto
        {
            ActiveLoanCount = activeLoanCount,
            MaxLoans = maxLoans,
            ActiveReservationCount = activeReservationCount,
            UnpaidFineAmount = unpaidFineAmount,
            DueSoonLoans = dueSoonLoans,
            NewArrivals = newArrivals
        };
    }

    private async Task<LibrarianDashboardDto> BuildLibrarianAsync(DateTimeOffset now, CancellationToken ct)
    {
        var todayVn = VietnamCalendar.ToLocalDate(now);
        var todayStartUtc = VietnamCalendar.StartOfDayUtc(todayVn);
        var tomorrowStartUtc = VietnamCalendar.StartOfDayUtc(todayVn.AddDays(1));

        var borrowsToday = await db.Loans
            .AsNoTracking()
            .CountAsync(l => l.BorrowDate >= todayStartUtc && l.BorrowDate < tomorrowStartUtc, ct);

        var returnsToday = await db.Loans
            .AsNoTracking()
            .CountAsync(l => l.ReturnDate >= todayStartUtc && l.ReturnDate < tomorrowStartUtc, ct);

        var pendingPage = await reservationQueries.GetPagedAsync(
            new ReservationSearchQuery { Status = ReservationStatus.Pending, Page = 1, PageSize = PendingReservationsLimit },
            readerId: null,
            ct);

        // BR-17: tính cả phiếu Borrowed đã sang ngày mới sau DueDate theo giờ Việt Nam dù job chưa đánh dấu.
        var overdueLoanCount = await db.Loans
            .AsNoTracking()
            .CountAsync(l => l.Status != LoanStatus.Returned
                && (l.Status == LoanStatus.Overdue || l.DueDate < todayStartUtc), ct);

        var lowStockBooks = await BookSummaryProjection.ProjectBookSummariesAsync(
            db.Books
                .AsNoTracking()
                .Where(b => b.IsActive && b.AvailableCopies <= LowStockThreshold)
                .OrderBy(b => b.AvailableCopies)
                .ThenBy(b => b.Title)
                .ThenBy(b => b.BookId)
                .Take(LowStockLimit),
            ct);

        return new LibrarianDashboardDto
        {
            BorrowsToday = borrowsToday,
            ReturnsToday = returnsToday,
            PendingReservationCount = pendingPage.TotalCount,
            OverdueLoanCount = overdueLoanCount,
            PendingReservations = pendingPage.Items,
            LowStockBooks = lowStockBooks
        };
    }

    private async Task<AdminDashboardDto> BuildAdminAsync(DateTimeOffset now, CancellationToken ct)
    {
        var todayVn = VietnamCalendar.ToLocalDate(now);
        var monthStartVn = new DateOnly(todayVn.Year, todayVn.Month, 1);
        var monthStartUtc = VietnamCalendar.StartOfDayUtc(monthStartVn);
        var nextMonthStartUtc = VietnamCalendar.StartOfDayUtc(monthStartVn.AddMonths(1));

        var userCount = await db.Users.AsNoTracking().CountAsync(ct);
        var lockedUserCount = await db.Users.AsNoTracking().CountAsync(u => u.Status == UserStatus.Locked, ct);

        var finesCollectedThisMonth = await db.Fines
            .AsNoTracking()
            .Where(f => f.Status == FineStatus.Paid && f.PaidAt >= monthStartUtc && f.PaidAt < nextMonthStartUtc)
            .SumAsync(f => (decimal?)f.Amount, ct) ?? 0m;

        var borrowsThisMonth = await db.Loans
            .AsNoTracking()
            .CountAsync(l => l.BorrowDate >= monthStartUtc && l.BorrowDate < nextMonthStartUtc, ct);

        var trendSlots = ReportPeriodRules.LastMonths(AdminTrendMonths, now);
        var trendStartUtc = trendSlots[0].StartUtc;
        var trendEndUtc = trendSlots[^1].EndUtc;

        var borrowDates = await db.Loans
            .AsNoTracking()
            .Where(l => l.BorrowDate >= trendStartUtc && l.BorrowDate < trendEndUtc)
            .Select(l => l.BorrowDate)
            .ToListAsync(ct);

        var returnDates = await db.Loans
            .AsNoTracking()
            .Where(l => l.ReturnDate >= trendStartUtc && l.ReturnDate < trendEndUtc)
            .Select(l => l.ReturnDate!.Value)
            .ToListAsync(ct);

        var monthlyTrend = MonthlyTrendAggregator.BuildBorrowReturnTrend(trendSlots, borrowDates, returnDates);
        var recentActivity = (await auditLogQueries.GetAsync(
            new PagedQuery { Page = 1, PageSize = RecentActivityLimit },
            ct)).Items;

        return new AdminDashboardDto
        {
            UserCount = userCount,
            LockedUserCount = lockedUserCount,
            FinesCollectedThisMonth = finesCollectedThisMonth,
            BorrowsThisMonth = borrowsThisMonth,
            MonthlyTrend = monthlyTrend,
            RecentActivity = recentActivity
        };
    }
}

