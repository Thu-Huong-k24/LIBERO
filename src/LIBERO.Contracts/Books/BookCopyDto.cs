namespace LIBERO.Contracts.Books;

/// <summary>Một bản sao vật lý có mã vạch riêng (BR-19).</summary>
public sealed class BookCopyDto
{
    public required int BookCopyId { get; init; }

    public required int BookId { get; init; }

    public required string Barcode { get; init; }

    public required CopyCondition ConditionStatus { get; init; }

    public required CopyStatus Status { get; init; }
}
