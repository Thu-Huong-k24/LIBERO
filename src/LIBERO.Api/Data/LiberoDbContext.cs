using System.Text.RegularExpressions;
using LIBERO.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;

namespace LIBERO.Api.Data;

/// <summary>
/// DbContext của LIBERO (BE-002). Mô hình phải khớp <c>database/scripts/0001_init_schema.sql</c>: tên bảng, cột,
/// ràng buộc, index và default đều khai báo tường minh, và test <c>SchemaParityTests</c> so catalog PostgreSQL
/// của DB tạo từ script SQL với DB tạo từ migration. Sửa schema thì sửa script, mô hình, thêm migration và test.
/// </summary>
public class LiberoDbContext(DbContextOptions<LiberoDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Author> Authors => Set<Author>();
    public DbSet<Book> Books => Set<Book>();
    public DbSet<BookAuthor> BookAuthors => Set<BookAuthor>();
    public DbSet<BookCopy> BookCopies => Set<BookCopy>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<Loan> Loans => Set<Loan>();
    public DbSet<Fine> Fines => Set<Fine>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<Wishlist> Wishlists => Set<Wishlist>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<EmailOutbox> EmailOutbox => Set<EmailOutbox>();
    public DbSet<SystemConfig> SystemConfigs => Set<SystemConfig>();
    public DbSet<PasswordResetOtp> PasswordResetOtps => Set<PasswordResetOtp>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Script SQL chỉ tạo index khi khai báo; không để EF tự thêm index cho mọi khóa ngoại.
        configurationBuilder.Conventions.Remove(typeof(ForeignKeyIndexConvention));
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Mã hiển thị RS-xxxx / TX-xxxx (script SQL: CREATE SEQUENCE … START WITH).
        modelBuilder.HasSequence<long>(SequenceNames.ReservationCode).StartsAt(1001);
        modelBuilder.HasSequence<long>(SequenceNames.LoanCode).StartsAt(2401);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(LiberoDbContext).Assembly);

        // Cột snake_case: thuộc tính PascalCase đổi tên tự động, trừ khi đã đặt tên cột tường minh.
        foreach (var property in modelBuilder.Model.GetEntityTypes().SelectMany(e => e.GetProperties()))
        {
            if (property.GetColumnName() == property.Name)
                property.SetColumnName(ToSnakeCase(property.Name));
        }
    }

    internal static string ToSnakeCase(string name) =>
        Regex.Replace(name, "(?<=[a-z0-9])([A-Z])", "_$1").ToLowerInvariant();
}

/// <summary>Tên sequence PostgreSQL dùng sinh mã hiển thị.</summary>
public static class SequenceNames
{
    public const string ReservationCode = "reservation_code_seq";
    public const string LoanCode = "loan_code_seq";
}
