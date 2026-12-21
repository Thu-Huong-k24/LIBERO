using System.Text.RegularExpressions;
using LIBERO.Api.Data;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Books;
using LIBERO.Contracts.Loans;
using LIBERO.Contracts.Notifications;
using LIBERO.Contracts.Reservations;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace LIBERO.Api.Tests.Data;

/// <summary>
/// BE-002: ánh xạ EF chạy đúng trên PostgreSQL thật (DB tạo bằng migration): enum lưu chuỗi, default do DB điền,
/// và các ràng buộc quan trọng của schema thật sự chặn dữ liệu sai (đúng SQLSTATE và đúng tên ràng buộc).
/// </summary>
[Collection(PostgresFixture.CollectionName)]
public class DataModelTests(PostgresFixture postgres) : IAsyncLifetime
{
    private string _connectionString = null!;

    public async Task InitializeAsync() => _connectionString = await postgres.CreateMigratedDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private LiberoDbContext NewDb() => PostgresFixture.NewContext(_connectionString);

    // ---------- Ánh xạ và default ----------

    [Fact]
    public async Task BE_002_Enums_AreStoredAsStrings_MatchingSqlCheckValues()
    {
        await using var db = NewDb();
        var librarian = await Seed.AddUserAsync(db, UserRole.Librarian);
        var (book, copies) = await Seed.AddBookWithCopiesAsync(db);

        copies[0].Status = CopyStatus.Reserved;
        copies[0].ConditionStatus = CopyCondition.MinorDamage;
        await db.SaveChangesAsync();

        Assert.Equal("Librarian", await ScalarAsync($"SELECT role FROM users WHERE user_id = {librarian.UserId}"));
        Assert.Equal("Active", await ScalarAsync($"SELECT status FROM users WHERE user_id = {librarian.UserId}"));
        Assert.Equal("Reserved", await ScalarAsync($"SELECT status FROM book_copies WHERE book_copy_id = {copies[0].BookCopyId}"));
        Assert.Equal("MinorDamage", await ScalarAsync($"SELECT condition_status FROM book_copies WHERE book_copy_id = {copies[0].BookCopyId}"));

        await using var read = NewDb();
        var loaded = await read.BookCopies.SingleAsync(c => c.BookCopyId == copies[0].BookCopyId);
        Assert.Equal(CopyStatus.Reserved, loaded.Status);
        Assert.Equal(CopyCondition.MinorDamage, loaded.ConditionStatus);
        Assert.Equal(book.BookId, loaded.BookId);
    }

    [Fact]
    public async Task BE_002_BooleanFalse_IsPersisted_NotReplacedByDatabaseDefaultTrue()
    {
        // Lỗi kinh điển của EF: cột bool DEFAULT TRUE + giá trị false bị coi là "chưa gán" nên DB điền TRUE.
        await using var db = NewDb();
        var user = await Seed.AddUserAsync(db);
        var inactive = new Category { CategoryName = "Ngừng dùng " + Guid.NewGuid(), IsActive = false };
        var (book, _) = await Seed.AddBookWithCopiesAsync(db);
        book.IsActive = false;
        db.Categories.Add(inactive);
        db.Notifications.Add(new Notification
        {
            UserId = user.UserId, NotificationType = NotificationType.Info, Title = "t", Message = "m", IsRead = false
        });
        await db.SaveChangesAsync();

        Assert.False(await db.Categories.Where(c => c.CategoryId == inactive.CategoryId).Select(c => c.IsActive).SingleAsync());
        await using var read = NewDb();
        Assert.False((await read.Books.SingleAsync(b => b.BookId == book.BookId)).IsActive);
        Assert.False((await read.Notifications.SingleAsync(n => n.UserId == user.UserId)).IsRead);
    }

    [Fact]
    public async Task BE_002_DatabaseDefaults_FillCodesAndTimestamps()
    {
        await using var db = NewDb();
        var user = await Seed.AddUserAsync(db);
        var (book, copies) = await Seed.AddBookWithCopiesAsync(db, copies: 2);

        var reservation = Seed.NewReservation(user.UserId, book.BookId, copies[0].BookCopyId);
        var loan = Seed.NewLoan(user.UserId, copies[1].BookCopyId);
        db.AddRange(reservation, loan);
        await db.SaveChangesAsync();

        Assert.Matches(new Regex(@"^RS-\d+$"), reservation.ReservationCode); // BR-04: RS-xxxx
        Assert.Matches(new Regex(@"^TX-\d+$"), loan.LoanCode);
        Assert.Equal(ReservationStatus.Pending, reservation.Status);
        Assert.Equal(LoanStatus.Borrowed, loan.Status);

        // created_at do DB gán (CURRENT_TIMESTAMP), lưu UTC.
        Assert.True(Math.Abs((DateTimeOffset.UtcNow - user.CreatedAt).TotalMinutes) < 5);
        Assert.Equal(TimeSpan.Zero, user.CreatedAt.Offset);
    }

    [Fact]
    public async Task BE_002_CodeSequences_StartAtDocumentedValues_AndNeverRepeat()
    {
        await using var db = NewDb();
        var user = await Seed.AddUserAsync(db);
        var (book, copies) = await Seed.AddBookWithCopiesAsync(db, copies: 2);
        var first = Seed.NewReservation(user.UserId, book.BookId, copies[0].BookCopyId);
        db.Reservations.Add(first);
        await db.SaveChangesAsync();
        first.Status = ReservationStatus.Cancelled;
        first.ClosedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync();

        var second = Seed.NewReservation(user.UserId, book.BookId, copies[1].BookCopyId);
        db.Reservations.Add(second);
        await db.SaveChangesAsync();

        Assert.Equal("RS-1001", first.ReservationCode);
        Assert.Equal("RS-1002", second.ReservationCode);
    }

    [Fact]
    public async Task BE_002_TimestampsRoundTrip_AsUtc_AndNonUtcOffsetIsRejectedByNpgsql()
    {
        await using var db = NewDb();
        var user = await Seed.AddUserAsync(db);
        var (book, copies) = await Seed.AddBookWithCopiesAsync(db);
        var at = new DateTimeOffset(2026, 3, 1, 17, 30, 0, TimeSpan.Zero);
        var reservation = Seed.NewReservation(user.UserId, book.BookId, copies[0].BookCopyId, at);
        db.Reservations.Add(reservation);
        await db.SaveChangesAsync();

        await using var read = NewDb();
        var loaded = await read.Reservations.SingleAsync(r => r.ReservationId == reservation.ReservationId);
        Assert.Equal(at, loaded.ReservedAt);
        Assert.Equal(TimeSpan.Zero, loaded.ReservedAt.Offset);
        Assert.Equal(at.AddHours(24), loaded.ExpirationDate);

        // D-19: dữ liệu luôn UTC. Offset khác 0 bị từ chối thay vì lưu lệch giờ; mã nghiệp vụ phải đổi sang UTC trước khi ghi.
        var local = Seed.NewReservation(user.UserId, book.BookId, copies[0].BookCopyId,
            new DateTimeOffset(2026, 3, 1, 17, 30, 0, TimeSpan.FromHours(7)));
        local.Status = ReservationStatus.Cancelled;
        local.ClosedAt = at;
        await using var write = NewDb();
        write.Reservations.Add(local);
        await Assert.ThrowsAnyAsync<Exception>(() => write.SaveChangesAsync());
    }

    [Fact]
    public async Task BE_002_RelationshipsAndPrimaryAuthor_RoundTrip()
    {
        await using var db = NewDb();
        var (book, _) = await Seed.AddBookWithCopiesAsync(db, copies: 3);
        var user = await Seed.AddUserAsync(db);
        db.Wishlists.Add(new Wishlist { UserId = user.UserId, BookId = book.BookId });
        db.Reviews.Add(new Review { UserId = user.UserId, BookId = book.BookId, Rating = 5, Comment = "Hay" });
        await db.SaveChangesAsync();

        await using var read = NewDb();
        var loaded = await read.Books
            .Include(b => b.Category).Include(b => b.Copies).Include(b => b.BookAuthors).ThenInclude(a => a.Author)
            .SingleAsync(b => b.BookId == book.BookId);

        Assert.Equal(3, loaded.Copies.Count);
        Assert.Equal(1, loaded.BookAuthors.Single().AuthorOrder); // tác giả chính = author_order 1
        Assert.StartsWith("Tác giả ", loaded.BookAuthors.Single().Author!.AuthorName);
        Assert.StartsWith("Thể loại ", loaded.Category!.CategoryName);
        Assert.Equal(1, await read.Wishlists.CountAsync(w => w.BookId == book.BookId));
        Assert.Equal(1, await read.Reviews.CountAsync(r => r.BookId == book.BookId));
    }

    [Fact]
    public async Task BE_002_JsonbAndInetColumns_RoundTrip()
    {
        await using var db = NewDb();
        var user = await Seed.AddUserAsync(db);
        var audit = new AuditLog
        {
            UserId = user.UserId,
            Action = "Thu phạt",
            EntityType = "Fine",
            EntityId = "7",
            Details = """{"amount":10000}""",
            IpAddress = System.Net.IPAddress.Parse("10.1.2.3")
        };
        db.AuditLogs.Add(audit);
        db.SystemConfigs.Add(new SystemConfig { ConfigKey = "LoanDays", ConfigValue = "14", UpdatedBy = user.UserId });
        await db.SaveChangesAsync();

        await using var read = NewDb();
        var loaded = await read.AuditLogs.SingleAsync(a => a.AuditLogId == audit.AuditLogId);
        Assert.Contains("10000", loaded.Details);
        Assert.Equal("10.1.2.3", loaded.IpAddress!.ToString());
        Assert.Equal("14", (await read.SystemConfigs.SingleAsync(c => c.ConfigKey == "LoanDays")).ConfigValue);
    }

    // ---------- Ràng buộc của schema ----------

    [Fact]
    public async Task BE_002_BR_40_AvailableCopiesCannotExceedTotal()
    {
        await using var db = NewDb();
        var (book, _) = await Seed.AddBookWithCopiesAsync(db, copies: 1);
        book.AvailableCopies = 2;
        await AssertViolationAsync(db, PostgresErrorCodes.CheckViolation, "ck_books_available_le_total");
    }

    [Fact]
    public async Task BE_002_BR_40_AvailableCopiesCannotBeNegative()
    {
        await using var db = NewDb();
        var (book, _) = await Seed.AddBookWithCopiesAsync(db, copies: 1);
        book.AvailableCopies = -1;
        await AssertViolationAsync(db, PostgresErrorCodes.CheckViolation, "books_available_copies_check");
    }

    [Fact]
    public async Task BE_002_BR_26_EmailMustBeLowerCase_AndUnique()
    {
        await using var db = NewDb();
        var user = Seed.NewUser();
        user.Email = user.Email.ToUpperInvariant();
        db.Users.Add(user);
        await AssertViolationAsync(db, PostgresErrorCodes.CheckViolation, "ck_users_email_lower");

        await using var db2 = NewDb();
        var first = await Seed.AddUserAsync(db2);
        var duplicate = Seed.NewUser();
        duplicate.Email = first.Email;
        db2.Users.Add(duplicate);
        await AssertViolationAsync(db2, PostgresErrorCodes.UniqueViolation, "uq_users_email");
    }

    [Fact]
    public async Task BE_002_BR_28_LockedAccountNeedsReasonAndTimestamp()
    {
        await using var db = NewDb();
        var user = Seed.NewUser();
        user.Status = UserStatus.Locked;
        user.LockedAt = DateTimeOffset.UtcNow; // thiếu lý do
        db.Users.Add(user);
        await AssertViolationAsync(db, PostgresErrorCodes.CheckViolation, "ck_users_lock_reason");

        await using var db2 = NewDb();
        var locked = Seed.NewUser();
        locked.Status = UserStatus.Locked;
        locked.LockReason = "Vi phạm nội quy";
        locked.LockedAt = DateTimeOffset.UtcNow;
        db2.Users.Add(locked);
        await db2.SaveChangesAsync(); // đủ lý do và thời điểm thì hợp lệ
    }

    [Fact]
    public async Task BE_002_D_06_CategoryNamesAreUniqueIgnoringCase()
    {
        await using var db = NewDb();
        var name = "Khoa học " + Guid.NewGuid().ToString("N")[..6];
        db.Categories.Add(new Category { CategoryName = name });
        await db.SaveChangesAsync();

        db.Categories.Add(new Category { CategoryName = name.ToUpperInvariant() });
        await AssertViolationAsync(db, PostgresErrorCodes.UniqueViolation, "uq_categories_name_lower");
    }

    [Fact]
    public async Task BE_002_BR_18_DamagedOrLostCopyMustBeWithdrawn()
    {
        await using var db = NewDb();
        var (_, copies) = await Seed.AddBookWithCopiesAsync(db);
        copies[0].ConditionStatus = CopyCondition.Damaged; // vẫn Available
        await AssertViolationAsync(db, PostgresErrorCodes.CheckViolation, "ck_book_copies_damaged_withdrawn");
    }

    [Fact]
    public async Task BE_002_BR_39_OneCopyCannotHaveTwoActiveReservations()
    {
        await using var db = NewDb();
        var a = await Seed.AddUserAsync(db);
        var b = await Seed.AddUserAsync(db);
        var (book, copies) = await Seed.AddBookWithCopiesAsync(db);
        db.Reservations.Add(Seed.NewReservation(a.UserId, book.BookId, copies[0].BookCopyId));
        await db.SaveChangesAsync();

        db.Reservations.Add(Seed.NewReservation(b.UserId, book.BookId, copies[0].BookCopyId));
        await AssertViolationAsync(db, PostgresErrorCodes.UniqueViolation, "uq_reservations_copy_active");
    }

    [Fact]
    public async Task BE_002_BR_15_ReaderHasOneActiveReservationPerTitle_ButCanRebookAfterCancel()
    {
        await using var db = NewDb();
        var user = await Seed.AddUserAsync(db);
        var (book, copies) = await Seed.AddBookWithCopiesAsync(db, copies: 2);
        var first = Seed.NewReservation(user.UserId, book.BookId, copies[0].BookCopyId);
        db.Reservations.Add(first);
        await db.SaveChangesAsync();

        db.Reservations.Add(Seed.NewReservation(user.UserId, book.BookId, copies[1].BookCopyId));
        await AssertViolationAsync(db, PostgresErrorCodes.UniqueViolation, "uq_reservations_user_book_active");

        // Đơn cũ đã đóng thì không còn tính là "đang mở" (index một phần), độc giả đặt lại được.
        await using var db2 = NewDb();
        var old = await db2.Reservations.SingleAsync(r => r.ReservationId == first.ReservationId);
        old.Status = ReservationStatus.Cancelled;
        old.ClosedAt = DateTimeOffset.UtcNow;
        db2.Reservations.Add(Seed.NewReservation(user.UserId, book.BookId, copies[1].BookCopyId));
        await db2.SaveChangesAsync();
    }

    [Fact]
    public async Task BE_002_BR_04_ReservedCopyMustBelongToTheReservedTitle()
    {
        await using var db = NewDb();
        var user = await Seed.AddUserAsync(db);
        var (bookA, _) = await Seed.AddBookWithCopiesAsync(db);
        var (_, copiesB) = await Seed.AddBookWithCopiesAsync(db);

        // Bản sao của sách B nhưng đơn đặt sách A: khóa ngoại composite chặn.
        db.Reservations.Add(Seed.NewReservation(user.UserId, bookA.BookId, copiesB[0].BookCopyId));
        await AssertViolationAsync(db, PostgresErrorCodes.ForeignKeyViolation, "fk_reservations_copy_book");
    }

    [Fact]
    public async Task BE_002_BR_04_ActiveReservationMustHoldACopy()
    {
        await using var db = NewDb();
        var user = await Seed.AddUserAsync(db);
        var (book, _) = await Seed.AddBookWithCopiesAsync(db);
        var reservation = Seed.NewReservation(user.UserId, book.BookId, 0);
        reservation.BookCopyId = null;
        db.Reservations.Add(reservation);
        await AssertViolationAsync(db, PostgresErrorCodes.CheckViolation, "ck_reservation_active_copy");
    }

    [Fact]
    public async Task BE_002_BR_38_OneCopyCannotHaveTwoOpenLoans()
    {
        await using var db = NewDb();
        var a = await Seed.AddUserAsync(db);
        var b = await Seed.AddUserAsync(db);
        var (_, copies) = await Seed.AddBookWithCopiesAsync(db);
        db.Loans.Add(Seed.NewLoan(a.UserId, copies[0].BookCopyId));
        await db.SaveChangesAsync();

        db.Loans.Add(Seed.NewLoan(b.UserId, copies[0].BookCopyId));
        await AssertViolationAsync(db, PostgresErrorCodes.UniqueViolation, "uq_loans_active_copy");
    }

    [Fact]
    public async Task BE_002_BR_13_LoanFromReservationMustMatchReaderAndCopy()
    {
        await using var db = NewDb();
        var owner = await Seed.AddUserAsync(db);
        var other = await Seed.AddUserAsync(db);
        var (book, copies) = await Seed.AddBookWithCopiesAsync(db);
        var reservation = Seed.NewReservation(owner.UserId, book.BookId, copies[0].BookCopyId);
        db.Reservations.Add(reservation);
        await db.SaveChangesAsync();

        // Người khác mượn qua đơn của owner: khóa ngoại composite (có trong migration bằng SQL) chặn.
        var stolen = Seed.NewLoan(other.UserId, copies[0].BookCopyId);
        stolen.ReservationId = reservation.ReservationId;
        db.Loans.Add(stolen);
        await AssertViolationAsync(db, PostgresErrorCodes.ForeignKeyViolation, "fk_loans_reservation_match");

        // Đúng độc giả, đúng bản sao thì hợp lệ.
        await using var db2 = NewDb();
        var valid = Seed.NewLoan(owner.UserId, copies[0].BookCopyId);
        valid.ReservationId = reservation.ReservationId;
        db2.Loans.Add(valid);
        await db2.SaveChangesAsync();
    }

    [Fact]
    public async Task BE_002_BR_40_ALoanCarriesAtMostOneFinePerType()
    {
        await using var db = NewDb();
        var user = await Seed.AddUserAsync(db);
        var (_, copies) = await Seed.AddBookWithCopiesAsync(db);
        var loan = Seed.NewLoan(user.UserId, copies[0].BookCopyId);
        db.Loans.Add(loan);
        await db.SaveChangesAsync();

        db.Fines.Add(new Fine { LoanId = loan.LoanId, FineType = FineType.Overdue, OverdueDays = 2, Amount = 10_000m, Reason = "Trễ 2 ngày" });
        await db.SaveChangesAsync();

        db.Fines.Add(new Fine { LoanId = loan.LoanId, FineType = FineType.Overdue, OverdueDays = 3, Amount = 15_000m, Reason = "Trễ lần nữa" });
        await AssertViolationAsync(db, PostgresErrorCodes.UniqueViolation, "uq_fines_loan_type");
    }

    [Fact]
    public async Task BE_002_BR_36_AuditLogIsAppendOnly()
    {
        await using var db = NewDb();
        var audit = new AuditLog { Action = "Đăng nhập" };
        db.AuditLogs.Add(audit);
        await db.SaveChangesAsync();

        // Ghi đè và xóa đều bị trigger chặn, kể cả với tài khoản ứng dụng.
        var update = await Assert.ThrowsAsync<PostgresException>(() =>
            ExecAsync($"UPDATE audit_logs SET action = 'Sửa' WHERE audit_log_id = {audit.AuditLogId}"));
        Assert.Equal(PostgresErrorCodes.RestrictViolation, update.SqlState);

        var delete = await Assert.ThrowsAsync<PostgresException>(() =>
            ExecAsync($"DELETE FROM audit_logs WHERE audit_log_id = {audit.AuditLogId}"));
        Assert.Equal(PostgresErrorCodes.RestrictViolation, delete.SqlState);
    }

    [Fact]
    public async Task BE_002_BR_35_BusinessParametersMustBePositiveNumbers()
    {
        await using var db = NewDb();
        db.SystemConfigs.Add(new SystemConfig { ConfigKey = "FineRate", ConfigValue = "0" });
        await AssertViolationAsync(db, PostgresErrorCodes.CheckViolation, "ck_system_configs_business_positive");

        await using var db2 = NewDb();
        db2.SystemConfigs.Add(new SystemConfig { ConfigKey = "MaxBooks", ConfigValue = "\"năm\"" });
        await AssertViolationAsync(db2, PostgresErrorCodes.CheckViolation, "ck_system_configs_business_positive");
    }

    // ---------- DR-09: miền giá trị Notifications.Level và kiểu giá trị SystemConfigs (TC-DATA-001…004) ----------

    [Theory]
    [InlineData("Info")]
    [InlineData("Success")]
    [InlineData("Warning")]
    [InlineData("Error")]
    public async Task DR_09_BR_25_NotificationLevel_EveryEnumValue_IsAccepted(string level)
    {
        await using var db = NewDb();
        var user = await Seed.AddUserAsync(db);

        await ExecAsync($"INSERT INTO notifications (user_id, notification_type, title, message) VALUES ({user.UserId}, '{level}', 't', 'm')");

        Assert.Equal(level, await ScalarAsync($"SELECT notification_type FROM notifications WHERE user_id = {user.UserId}"));
    }

    [Theory]
    [InlineData("Critical")]
    [InlineData("info")]
    [InlineData("")]
    public async Task DR_09_BR_25_NotificationLevel_OutsideEnum_IsRejected_AndNothingIsWritten(string level)
    {
        await using var db = NewDb();
        var user = await Seed.AddUserAsync(db);

        var pg = await Assert.ThrowsAsync<PostgresException>(() =>
            ExecAsync($"INSERT INTO notifications (user_id, notification_type, title, message) VALUES ({user.UserId}, '{level}', 't', 'm')"));

        Assert.Equal(PostgresErrorCodes.CheckViolation, pg.SqlState);
        Assert.Equal("0", await CountAsync($"SELECT count(*) FROM notifications WHERE user_id = {user.UserId}"));
    }

    [Theory]
    [InlineData("FineRate", "7500")]
    [InlineData("SmtpPort", "587")]
    [InlineData("SmtpEnableSsl", "true")]
    [InlineData("SmtpServer", "\"smtp.example.com\"")]
    public async Task DR_09_BR_35_SystemConfig_ValueOfTheRightType_IsStoredAndReadBack(string key, string json)
    {
        await ExecAsync($"INSERT INTO system_configs (config_key, config_value) VALUES ('{key}', '{json}'::jsonb) " +
                        "ON CONFLICT (config_key) DO UPDATE SET config_value = EXCLUDED.config_value");

        Assert.Equal(json, await ScalarAsync($"SELECT config_value::text FROM system_configs WHERE config_key = '{key}'"));
    }

    [Theory]
    [InlineData("FineRate", "\"7500\"", "ck_system_configs_business_positive")]
    [InlineData("SmtpPort", "\"587\"", "ck_system_configs_other_numeric")]
    [InlineData("SmtpEnableSsl", "\"true\"", "ck_system_configs_boolean")]
    [InlineData("SmtpEnableSsl", "1", "ck_system_configs_boolean")]
    public async Task DR_09_BR_35_SystemConfig_ValueOfTheWrongType_IsRejectedByCheckConstraint(string key, string json, string constraint)
    {
        var before = await ScalarAsync($"SELECT config_value::text FROM system_configs WHERE config_key = '{key}'");

        var pg = await Assert.ThrowsAsync<PostgresException>(() =>
            ExecAsync($"INSERT INTO system_configs (config_key, config_value) VALUES ('{key}', '{json}'::jsonb) " +
                      "ON CONFLICT (config_key) DO UPDATE SET config_value = EXCLUDED.config_value"));

        Assert.Equal(PostgresErrorCodes.CheckViolation, pg.SqlState);
        Assert.Equal(constraint, pg.ConstraintName);
        Assert.Equal(before, await ScalarAsync($"SELECT config_value::text FROM system_configs WHERE config_key = '{key}'"));
    }

    private async Task<string> CountAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, connection);
        return Convert.ToString(await cmd.ExecuteScalarAsync())!;
    }

    [Fact]
    public async Task BE_002_BR_31_OnlyOneOutstandingOtpPerUser()
    {
        await using var db = NewDb();
        var user = await Seed.AddUserAsync(db);
        var now = DateTimeOffset.UtcNow;
        db.PasswordResetOtps.Add(new PasswordResetOtp { UserId = user.UserId, OtpHash = "h1", CreatedAt = now, ExpiresAt = now.AddMinutes(5) });
        await db.SaveChangesAsync();

        db.PasswordResetOtps.Add(new PasswordResetOtp { UserId = user.UserId, OtpHash = "h2", CreatedAt = now, ExpiresAt = now.AddMinutes(5) });
        await AssertViolationAsync(db, PostgresErrorCodes.UniqueViolation, "uq_otp_user_outstanding");
    }

    [Fact]
    public async Task BE_002_UsersWithHistoryCannotBeDeleted()
    {
        await using var db = NewDb();
        var user = await Seed.AddUserAsync(db);
        var (_, copies) = await Seed.AddBookWithCopiesAsync(db);
        db.Loans.Add(Seed.NewLoan(user.UserId, copies[0].BookCopyId));
        await db.SaveChangesAsync();

        // ExecuteDelete gửi thẳng DELETE: kiểm khóa ngoại của DB, không phải kiểm tra phía client của EF.
        var ex = await Assert.ThrowsAsync<PostgresException>(() =>
            db.Users.Where(u => u.UserId == user.UserId).ExecuteDeleteAsync());
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, ex.SqlState);
        Assert.Equal("loans_user_id_fkey", ex.ConstraintName);
    }

    // ---------- Outbox email (NFR 10.6, BR-11) ----------

    private static EmailOutbox NewEmail(string? dedupeKey = null) => new()
    {
        ToAddress = "doc.gia@test.local", Subject = "Đặt giữ thành công", Body = "Nội dung", DedupeKey = dedupeKey
    };

    [Fact]
    public async Task BE_009_NFR_10_6_EmailOutbox_DefaultsToPending_AttemptsZero_DueNow_StoredAsString()
    {
        await using var db = NewDb();
        var before = DateTimeOffset.UtcNow.AddSeconds(-5);
        var email = NewEmail();
        db.EmailOutbox.Add(email);
        await db.SaveChangesAsync();

        Assert.Equal("Pending", await ScalarAsync($"SELECT status FROM email_outbox WHERE email_id = {email.EmailId}"));
        await using var read = NewDb();
        var loaded = await read.EmailOutbox.SingleAsync(e => e.EmailId == email.EmailId);
        Assert.Equal(EmailStatus.Pending, loaded.Status);
        Assert.Equal(0, loaded.Attempts);
        Assert.True(loaded.NextAttemptAt > before && loaded.NextAttemptAt <= DateTimeOffset.UtcNow.AddSeconds(5));
        Assert.Null(loaded.SentAt);
    }

    [Fact]
    public async Task BE_009_EmailOutbox_PendingWithoutBody_IsRejected()
    {
        await using var db = NewDb();
        var email = NewEmail();
        email.Body = null;
        db.EmailOutbox.Add(email);

        await AssertViolationAsync(db, PostgresErrorCodes.CheckViolation, "ck_email_outbox_pending_has_body");
    }

    [Fact]
    public async Task BE_009_EmailOutbox_SentRequiresSentAt_AndOnlySentMayHaveIt()
    {
        await using var db = NewDb();
        var sentWithoutTime = NewEmail();
        sentWithoutTime.Status = EmailStatus.Sent;
        db.EmailOutbox.Add(sentWithoutTime);
        await AssertViolationAsync(db, PostgresErrorCodes.CheckViolation, "ck_email_outbox_sent_fields");

        await using var db2 = NewDb();
        var pendingWithTime = NewEmail();
        pendingWithTime.SentAt = DateTimeOffset.UtcNow;
        db2.EmailOutbox.Add(pendingWithTime);
        await AssertViolationAsync(db2, PostgresErrorCodes.CheckViolation, "ck_email_outbox_sent_fields");
    }

    [Fact]
    public async Task BE_009_EmailOutbox_AfterSending_BodyCanBeCleared_SoOtpIsNotKept()
    {
        await using var db = NewDb();
        var email = NewEmail();
        email.Body = "Mã OTP của bạn: 123456";
        db.EmailOutbox.Add(email);
        await db.SaveChangesAsync();

        email.Status = EmailStatus.Sent;
        email.SentAt = DateTimeOffset.UtcNow;
        email.Body = null;
        email.Attempts = 1;
        await db.SaveChangesAsync();

        Assert.Null(await ScalarAsync($"SELECT body FROM email_outbox WHERE email_id = {email.EmailId}"));
    }

    [Fact]
    public async Task BE_009_EmailOutbox_FailedKeepsLastError_AndNegativeAttemptsAreRejected()
    {
        await using var db = NewDb();
        var email = NewEmail();
        email.Status = EmailStatus.Failed;
        email.Attempts = 5;
        email.LastError = "SMTP timeout";
        db.EmailOutbox.Add(email);
        await db.SaveChangesAsync();

        await using var db2 = NewDb();
        var negative = NewEmail();
        negative.Attempts = -1;
        db2.EmailOutbox.Add(negative);
        await AssertViolationAsync(db2, PostgresErrorCodes.CheckViolation, "email_outbox_attempts_check");
    }

    [Fact]
    public async Task BE_009_BR_11_EmailOutbox_SameDedupeKeyTwice_IsRejected_ButNullKeysAreUnlimited()
    {
        await using var db = NewDb();
        var key = "reservation-expiring:" + Guid.NewGuid().ToString("N");
        db.EmailOutbox.Add(NewEmail(key));
        db.EmailOutbox.AddRange(NewEmail(), NewEmail(), NewEmail());
        await db.SaveChangesAsync();

        db.EmailOutbox.Add(NewEmail(key)); // job nhắc chạy lặp: lần hai bị chặn, không gửi trùng
        await AssertViolationAsync(db, PostgresErrorCodes.UniqueViolation, "uq_email_outbox_dedupe");
    }

    [Fact]
    public async Task BE_009_EmailOutbox_DeletingTheUser_KeepsTheEmail_WithUserIdNull()
    {
        await using var db = NewDb();
        var user = await Seed.AddUserAsync(db);
        var email = NewEmail();
        email.UserId = user.UserId;
        db.EmailOutbox.Add(email);
        await db.SaveChangesAsync();

        await db.Users.Where(u => u.UserId == user.UserId).ExecuteDeleteAsync();

        await using var read = NewDb();
        var loaded = await read.EmailOutbox.SingleAsync(e => e.EmailId == email.EmailId);
        Assert.Null(loaded.UserId);
        Assert.Equal("doc.gia@test.local", loaded.ToAddress);
    }

    // ---------- Hỗ trợ ----------

    private static async Task AssertViolationAsync(LiberoDbContext db, string sqlState, string constraintName)
    {
        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var pg = Assert.IsType<PostgresException>(ex.InnerException);
        Assert.Equal(sqlState, pg.SqlState);
        Assert.Equal(constraintName, pg.ConstraintName);
    }

    private async Task<string?> ScalarAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, connection);
        var value = await cmd.ExecuteScalarAsync();
        return value is DBNull ? null : (string?)value;
    }

    private async Task ExecAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, connection);
        await cmd.ExecuteNonQueryAsync();
    }
}
