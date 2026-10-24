namespace LIBERO.Contracts.Books;

/// <summary>Tổng kết sau khi commit import (UC-13 [E5]: "thông báo số dòng lỗi").</summary>
public sealed class BookImportResultDto
{
    public required int ImportedRows { get; init; }

    public required int SkippedRows { get; init; }
}
