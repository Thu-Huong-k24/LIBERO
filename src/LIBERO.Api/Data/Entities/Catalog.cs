using LIBERO.Contracts.Books;

namespace LIBERO.Api.Data.Entities;

/// <summary>Bảng <c>categories</c>.</summary>
public class Category
{
    public long CategoryId { get; set; }
    public required string CategoryName { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>Bảng <c>authors</c>.</summary>
public class Author
{
    public long AuthorId { get; set; }
    public required string AuthorName { get; set; }
    public string? Biography { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>Bảng <c>books</c> (đầu sách). <see cref="TotalCopies"/>/<see cref="AvailableCopies"/> là bộ đếm phi chuẩn (DR-04).</summary>
public class Book
{
    public long BookId { get; set; }
    public required string Title { get; set; }
    public required string Isbn { get; set; }
    public long CategoryId { get; set; }
    public string? Publisher { get; set; }
    public short? PublicationYear { get; set; }
    public decimal Price { get; set; }
    public string? CallNumber { get; set; }
    public string? ShelfLocation { get; set; }
    public string? Summary { get; set; }
    public string? CoverImageUrl { get; set; }

    /// <summary>Phải đổi cùng transaction với <c>book_copies</c> (BR-38, BR-40).</summary>
    public int TotalCopies { get; set; }

    /// <summary>0 ≤ AvailableCopies ≤ TotalCopies (CHECK ở DB).</summary>
    public int AvailableCopies { get; set; }

    public decimal RatingAverage { get; set; }
    public int RatingCount { get; set; }
    public bool IsActive { get; set; } = true;

    /// <summary>Văn bản đã chuẩn hóa (không dấu, chữ thường) để tìm kiếm (D-30).</summary>
    public string SearchText { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public Category? Category { get; set; }
    public List<BookAuthor> BookAuthors { get; set; } = [];
    public List<BookCopy> Copies { get; set; } = [];
}

/// <summary>Bảng <c>book_authors</c>. Tác giả chính là dòng có <see cref="AuthorOrder"/> = 1.</summary>
public class BookAuthor
{
    public long BookId { get; set; }
    public long AuthorId { get; set; }
    public short AuthorOrder { get; set; } = 1;

    public Book? Book { get; set; }
    public Author? Author { get; set; }
}

/// <summary>Bảng <c>book_copies</c> (bản sao vật lý). Khóa theo <see cref="BookCopyId"/> tăng dần (BR-38, BR-39).</summary>
public class BookCopy
{
    public long BookCopyId { get; set; }
    public long BookId { get; set; }
    public required string Barcode { get; set; }
    public CopyCondition ConditionStatus { get; set; } = CopyCondition.Good;
    public CopyStatus Status { get; set; } = CopyStatus.Available;
    public string? FloorLabel { get; set; }
    public string? ShelfLabel { get; set; }
    public DateOnly? AcquiredAt { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public Book? Book { get; set; }
}
