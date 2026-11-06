using LIBERO.Models;

namespace LIBERO.Services.Data;

/// <summary>Điều kiện lọc/phân trang sách. Page bắt đầu từ 1.</summary>
public sealed record BookQuery(
    string? Keyword = null,
    string? Category = null,
    StockStatus? Status = null,
    int Page = 1,
    int PageSize = 8);

public sealed record LoanQuery(string? Keyword = null, LoanStatus? Status = null, int Page = 1, int PageSize = 20, string? BorrowerId = null);

/// <summary>Lọc đơn đặt giữ của một độc giả.</summary>
public sealed record ReservationQuery(string? Keyword = null);

public sealed record UserQuery(string? Keyword = null, UserRole? Role = null, AccountStatus? Status = null, int Page = 1, int PageSize = 20);

/// <summary>Số liệu tồn kho tổng hợp.</summary>
public sealed record BookStockSummary(int TotalTitles, int TotalCopies, int AvailableCopies);

/// <summary>Số liệu mượn trả tổng hợp.</summary>
public sealed record LoanSummary(int ActiveLoans, int OverdueLoans, decimal TotalFines, int BorrowedToday = 0, int ReturnedToday = 0);

/// <summary>Số liệu người dùng tổng hợp.</summary>
public sealed record UserSummary(int TotalUsers, int LockedUsers);
