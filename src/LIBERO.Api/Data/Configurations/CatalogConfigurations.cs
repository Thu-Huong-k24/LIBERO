using LIBERO.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LIBERO.Api.Data.Configurations;

internal sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> b)
    {
        b.ToTable("categories");
        b.HasKey(x => x.CategoryId).HasName("categories_pkey");
        b.Property(x => x.CategoryName).HasMaxLength(100);
        b.Property(x => x.Description).HasMaxLength(500);
        b.Property(x => x.IsActive).DefaultSql("TRUE");
        b.Property(x => x.CreatedAt).DefaultNow();
        // D-06: tìm-hoặc-tạo theo tên không phân biệt hoa thường — index duy nhất trên lower(category_name)
        // là index biểu thức nên EF không mô hình hóa được; có trong migration (xem InitialSchema).
    }
}

internal sealed class AuthorConfiguration : IEntityTypeConfiguration<Author>
{
    public void Configure(EntityTypeBuilder<Author> b)
    {
        b.ToTable("authors");
        b.HasKey(x => x.AuthorId).HasName("authors_pkey");
        b.Property(x => x.AuthorName).HasMaxLength(150);
        b.Property(x => x.Biography).HasColumnType("text");
        b.Property(x => x.CreatedAt).DefaultNow();
    }
}

internal sealed class BookConfiguration : IEntityTypeConfiguration<Book>
{
    public void Configure(EntityTypeBuilder<Book> b)
    {
        b.ToTable("books", t =>
        {
            t.HasCheckConstraint("books_publication_year_check", "publication_year IS NULL OR publication_year BETWEEN 1000 AND 2200");
            t.HasCheckConstraint("books_price_check", "price >= 0");
            t.HasCheckConstraint("books_total_copies_check", "total_copies >= 0");
            t.HasCheckConstraint("books_available_copies_check", "available_copies >= 0");
            t.HasCheckConstraint("books_rating_average_check", "rating_average BETWEEN 0 AND 5");
            t.HasCheckConstraint("books_rating_count_check", "rating_count >= 0");
            t.HasCheckConstraint("ck_books_available_le_total", "available_copies <= total_copies");
        });

        b.HasKey(x => x.BookId).HasName("books_pkey");
        b.Property(x => x.Title).HasMaxLength(250);
        b.Property(x => x.Isbn).HasMaxLength(20);
        b.Property(x => x.Publisher).HasMaxLength(150);
        b.Property(x => x.Price).HasPrecision(12, 2).DefaultSql("0");
        b.Property(x => x.CallNumber).HasMaxLength(50);
        b.Property(x => x.ShelfLocation).HasMaxLength(100);
        b.Property(x => x.Summary).HasColumnType("text");
        b.Property(x => x.CoverImageUrl).HasMaxLength(1000);
        b.Property(x => x.TotalCopies).DefaultSql("0");
        b.Property(x => x.AvailableCopies).DefaultSql("0");
        b.Property(x => x.RatingAverage).HasPrecision(3, 2).DefaultSql("0");
        b.Property(x => x.RatingCount).DefaultSql("0");
        b.Property(x => x.IsActive).DefaultSql("TRUE");
        b.Property(x => x.SearchText).HasMaxLength(1000).DefaultSql("''");
        b.Property(x => x.CreatedAt).DefaultNow();
        b.Property(x => x.UpdatedAt).DefaultNow();

        b.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId)
            .HasConstraintName("books_category_id_fkey").OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(x => x.Isbn).IsUnique().HasDatabaseName("uq_books_isbn");
        b.HasIndex(x => new { x.CategoryId, x.IsActive }).HasDatabaseName("ix_books_category_active");
        // ix_books_title_lower (lower(title)) và ix_books_search_text_gin (pg_trgm gin_trgm_ops) là index biểu thức/operator class, có trong migration.
    }
}

internal sealed class BookAuthorConfiguration : IEntityTypeConfiguration<BookAuthor>
{
    public void Configure(EntityTypeBuilder<BookAuthor> b)
    {
        b.ToTable("book_authors", t => t.HasCheckConstraint("book_authors_author_order_check", "author_order > 0"));
        b.HasKey(x => new { x.BookId, x.AuthorId }).HasName("book_authors_pkey");
        b.Property(x => x.AuthorOrder).DefaultSql("1");

        b.HasOne(x => x.Book).WithMany(x => x.BookAuthors).HasForeignKey(x => x.BookId)
            .HasConstraintName("book_authors_book_id_fkey").OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Author).WithMany().HasForeignKey(x => x.AuthorId)
            .HasConstraintName("book_authors_author_id_fkey").OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(x => new { x.BookId, x.AuthorOrder }).IsUnique().HasDatabaseName("uq_book_authors_order");
        b.HasIndex(x => new { x.AuthorId, x.BookId }).HasDatabaseName("ix_book_authors_author");
    }
}

internal sealed class BookCopyConfiguration : IEntityTypeConfiguration<BookCopy>
{
    public void Configure(EntityTypeBuilder<BookCopy> b)
    {
        b.ToTable("book_copies", t =>
        {
            t.HasCheckConstraint("book_copies_condition_status_check",
                "condition_status IN ('Good','MinorDamage','Damaged','Lost')");
            t.HasCheckConstraint("book_copies_status_check", "status IN ('Available','Reserved','Borrowed','Withdrawn')");
            // BR-18: bản sao Damaged hoặc Lost phải rút khỏi lưu hành.
            t.HasCheckConstraint("ck_book_copies_damaged_withdrawn",
                "condition_status NOT IN ('Damaged','Lost') OR status = 'Withdrawn'");
        });

        b.HasKey(x => x.BookCopyId).HasName("book_copies_pkey");
        b.Property(x => x.Barcode).HasMaxLength(50);
        b.Property(x => x.ConditionStatus).HasConversion<string>().HasMaxLength(20).DefaultSql("'Good'");
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).DefaultSql("'Available'");
        b.Property(x => x.FloorLabel).HasMaxLength(30);
        b.Property(x => x.ShelfLabel).HasMaxLength(50);
        b.Property(x => x.AcquiredAt).HasColumnType("date");
        b.Property(x => x.Notes).HasMaxLength(500);
        b.Property(x => x.CreatedAt).DefaultNow();

        b.HasOne(x => x.Book).WithMany(x => x.Copies).HasForeignKey(x => x.BookId)
            .HasConstraintName("book_copies_book_id_fkey").OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(x => x.Barcode).IsUnique().HasDatabaseName("uq_book_copies_barcode");
        // Đích của khóa ngoại composite: bản sao được giữ phải thuộc đúng đầu sách được đặt.
        b.HasAlternateKey(x => new { x.BookCopyId, x.BookId }).HasName("uq_book_copies_id_book");
        b.HasIndex(x => new { x.BookId, x.Status }).HasDatabaseName("ix_book_copies_book_status");
        b.HasIndex(x => x.Status).HasDatabaseName("ix_book_copies_status");
    }
}
