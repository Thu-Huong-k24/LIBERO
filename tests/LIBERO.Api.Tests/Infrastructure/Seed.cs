using LIBERO.Api.Data;
using LIBERO.Api.Data.Entities;
using LIBERO.Contracts.Users;

namespace LIBERO.Api.Tests.Infrastructure;

/// <summary>Dữ liệu mẫu tối thiểu cho test DB. Mọi khóa duy nhất (mã, email, ISBN, barcode) đều ngẫu nhiên.</summary>
public static class Seed
{
    private static string Token() => Guid.NewGuid().ToString("N")[..10];

    public static User NewUser(UserRole role = UserRole.Reader)
    {
        var token = Token();
        return new User
        {
            UserCode = "T" + token,
            FullName = "Người dùng " + token,
            Email = $"{token}@test.local",
            PasswordHash = "$2a$11$test-only-hash",
            Role = role
        };
    }

    public static async Task<User> AddUserAsync(LiberoDbContext db, UserRole role = UserRole.Reader)
    {
        var user = NewUser(role);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    /// <summary>Thêm một đầu sách cùng <paramref name="copies"/> bản sao Available; bộ đếm Total/Available khớp số bản sao.</summary>
    public static async Task<(Book Book, List<BookCopy> Copies)> AddBookWithCopiesAsync(LiberoDbContext db, int copies = 1)
    {
        var token = Token();
        var category = new Category { CategoryName = "Thể loại " + token };
        var author = new Author { AuthorName = "Tác giả " + token };
        var book = new Book
        {
            Title = "Sách " + token,
            Isbn = "978" + Random.Shared.NextInt64(1_000_000_000L, 9_999_999_999L),
            Category = category,
            Price = 100_000m,
            TotalCopies = copies,
            AvailableCopies = copies
        };
        book.BookAuthors.Add(new BookAuthor { Author = author, AuthorOrder = 1 });
        var list = Enumerable.Range(1, copies).Select(i => new BookCopy { Barcode = $"LB-{token}-{i}" }).ToList();
        foreach (var copy in list)
            book.Copies.Add(copy);

        db.Books.Add(book);
        await db.SaveChangesAsync();
        return (book, list);
    }

    public static Reservation NewReservation(long userId, long bookId, long copyId, DateTimeOffset? now = null)
    {
        var reservedAt = now ?? DateTimeOffset.UtcNow;
        return new Reservation
        {
            UserId = userId,
            BookId = bookId,
            BookCopyId = copyId,
            ReservedAt = reservedAt,
            ExpirationDate = reservedAt.AddHours(24)
        };
    }

    public static Loan NewLoan(long userId, long copyId, DateTimeOffset? now = null)
    {
        var borrowDate = now ?? DateTimeOffset.UtcNow;
        return new Loan { UserId = userId, BookCopyId = copyId, BorrowDate = borrowDate, DueDate = borrowDate.AddDays(7) };
    }
}
