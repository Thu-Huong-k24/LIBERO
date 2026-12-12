namespace LIBERO.Models;

/// <summary>Kết quả kiểm tra điều kiện mượn của độc giả theo BR-07 / UC-10 bước 2.</summary>
public sealed record BorrowEligibility(
    LibraryUser? Member,
    int ActiveLoans,
    int OverdueLoans,
    decimal UnpaidFines,
    bool IsEligible,
    string? Reason,
    int? MaxLoans = null,
    bool IsActiveLoansKnown = true);
