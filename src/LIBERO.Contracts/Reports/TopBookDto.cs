namespace LIBERO.Contracts.Reports;

/// <summary>Một dòng "Sách mượn nhiều nhất" (Top 5 có thanh tiến độ, SCR-17).</summary>
public sealed class TopBookDto
{
    public required int BookId { get; init; }

    public required string Title { get; init; }

    public required string AuthorName { get; init; }

    public required int BorrowCount { get; init; }
}
