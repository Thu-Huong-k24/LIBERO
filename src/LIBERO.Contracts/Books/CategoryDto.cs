namespace LIBERO.Contracts.Books;

/// <summary>Thể loại sách (GET /api/categories, dùng cho bộ lọc UC-05).</summary>
public sealed class CategoryDto
{
    public required int CategoryId { get; init; }

    public required string CategoryName { get; init; }

    public string? Description { get; init; }
}
