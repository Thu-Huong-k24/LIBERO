using LIBERO.Api.Data;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Books;
using LIBERO.Contracts.Reservations;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace LIBERO.Api.Tests.Data;

/// <summary>
/// BR-38, BR-39: helper <c>SELECT … FOR UPDATE</c> khóa theo <c>BookCopyId</c> tăng dần. Chạy trên PostgreSQL thật
/// vì khóa hàng và deadlock chỉ tồn tại ở DB thật (CLAUDE.md §1, §3).
/// </summary>
[Collection(PostgresFixture.CollectionName)]
public class RowLockTests(PostgresFixture postgres) : IAsyncLifetime
{
    private string _connectionString = null!;

    public async Task InitializeAsync() => _connectionString = await postgres.CreateMigratedDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private LiberoDbContext NewDb() => PostgresFixture.NewContext(_connectionString);

    [Fact]
    public async Task BE_002_BR_38_Lock_OutsideTransaction_Throws_BecauseTheLockWouldBeReleasedImmediately()
    {
        // Không cần chạm DB: helper kiểm tra trước khi gửi câu lệnh.
        await using var db = PostgresFixture.NewContext("Host=localhost;Database=unused");

        await Assert.ThrowsAsync<InvalidOperationException>(() => db.LockBookCopiesAsync([1L]));
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.LockCopiesOfBookAsync(1));
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.LockBooksAsync([1L]));
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.LockReservationAsync(1));
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.LockLoanAsync(1));
    }

    [Fact]
    public async Task BE_002_BR_38_LockBookCopies_ReturnsAscendingByCopyId_WhateverTheInputOrder()
    {
        long[] ids;
        await using (var seedDb = NewDb())
        {
            var (_, copies) = await Seed.AddBookWithCopiesAsync(seedDb, copies: 4);
            ids = copies.Select(c => c.BookCopyId).ToArray();
        }

        await using var db = NewDb();
        await using var tx = await db.Database.BeginTransactionAsync();
        var locked = await db.LockBookCopiesAsync([ids[2], ids[0], ids[3], ids[1], ids[2]]); // lộn xộn, có trùng

        Assert.Equal(ids.Order(), locked.Select(c => c.BookCopyId));
    }

    [Fact]
    public async Task BE_002_BR_38_LockBookCopies_IgnoresMissingIds()
    {
        long copyId;
        await using (var seedDb = NewDb())
        {
            var (_, copies) = await Seed.AddBookWithCopiesAsync(seedDb);
            copyId = copies[0].BookCopyId;
        }

        await using var db = NewDb();
        await using var tx = await db.Database.BeginTransactionAsync();
        var locked = await db.LockBookCopiesAsync([copyId, 987_654_321L]);

        Assert.Equal(copyId, Assert.Single(locked).BookCopyId);
    }

    [Fact]
    public async Task BE_002_BR_04_LockCopiesOfBook_ReturnsOnlyThatTitle_AscendingByCopyId()
    {
        await using var db = NewDb();
        var (book, copies) = await Seed.AddBookWithCopiesAsync(db, copies: 3);
        await Seed.AddBookWithCopiesAsync(db, copies: 2); // sách khác không bị khóa/trả về

        await using var tx = await db.Database.BeginTransactionAsync();
        var locked = await db.LockCopiesOfBookAsync(book.BookId);

        Assert.Equal(copies.Select(c => c.BookCopyId).Order(), locked.Select(c => c.BookCopyId));
        Assert.All(locked, c => Assert.Equal(book.BookId, c.BookId));
    }

    [Fact]
    public async Task BE_002_BR_39_LockBooks_ReturnsAscendingByBookId()
    {
        long[] ids;
        await using (var seedDb = NewDb())
        {
            var a = await Seed.AddBookWithCopiesAsync(seedDb);
            var b = await Seed.AddBookWithCopiesAsync(seedDb);
            var c = await Seed.AddBookWithCopiesAsync(seedDb);
            ids = [a.Book.BookId, b.Book.BookId, c.Book.BookId];
        }

        await using var db = NewDb();
        await using var tx = await db.Database.BeginTransactionAsync();
        var locked = await db.LockBooksAsync(ids.Reverse());

        Assert.Equal(ids.Order(), locked.Select(b => b.BookId));
    }

    [Fact]
    public async Task BE_002_BR_38_LockReservationAndLoan_ReturnRowOrNullWhenMissing()
    {
        await using var seedDb = NewDb();
        var user = await Seed.AddUserAsync(seedDb);
        var (book, copies) = await Seed.AddBookWithCopiesAsync(seedDb, copies: 2);
        var reservation = Seed.NewReservation(user.UserId, book.BookId, copies[0].BookCopyId);
        var loan = Seed.NewLoan(user.UserId, copies[1].BookCopyId);
        seedDb.AddRange(reservation, loan);
        await seedDb.SaveChangesAsync();

        await using var db = NewDb();
        await using var tx = await db.Database.BeginTransactionAsync();

        Assert.Equal(reservation.ReservationCode, (await db.LockReservationAsync(reservation.ReservationId))!.ReservationCode);
        Assert.Equal(loan.LoanCode, (await db.LockLoanAsync(loan.LoanId))!.LoanCode);
        Assert.Null(await db.LockReservationAsync(987_654_321));
        Assert.Null(await db.LockLoanAsync(987_654_321));
    }

    [Fact]
    public async Task BE_002_BR_39_SecondTransaction_WaitsForTheLock_ThenSeesCommittedChange()
    {
        long copyId;
        await using (var seedDb = NewDb())
        {
            var (_, copies) = await Seed.AddBookWithCopiesAsync(seedDb);
            copyId = copies[0].BookCopyId;
        }

        await using var first = NewDb();
        await using var firstTx = await first.Database.BeginTransactionAsync();
        var firstCopy = Assert.Single(await first.LockBookCopiesAsync([copyId]));

        // Giao dịch thứ hai cùng xin khóa: phải bị chặn cho tới khi giao dịch đầu kết thúc.
        var secondResult = Task.Run(async () =>
        {
            await using var second = NewDb();
            await using var secondTx = await second.Database.BeginTransactionAsync();
            var copy = Assert.Single(await second.LockBookCopiesAsync([copyId]));
            return copy.Status;
        });

        var finishedEarly = await Task.WhenAny(secondResult, Task.Delay(TimeSpan.FromMilliseconds(1500)));
        Assert.NotSame(secondResult, finishedEarly); // vẫn đang chờ, chưa lấy được khóa

        firstCopy.Status = CopyStatus.Reserved;
        await first.SaveChangesAsync();
        await firstTx.CommitAsync();

        // Sau khi được khóa, giao dịch thứ hai thấy trạng thái ĐÃ commit chứ không phải trạng thái cũ (không "đặt trùng").
        Assert.Equal(CopyStatus.Reserved, await secondResult.WaitAsync(TimeSpan.FromSeconds(15)));
    }

    [Fact]
    public async Task BE_002_BR_38_LockReloadsEntitiesAlreadyTrackedWithStaleValues()
    {
        long copyId;
        await using var db = NewDb();
        {
            var (_, copies) = await Seed.AddBookWithCopiesAsync(db);
            copyId = copies[0].BookCopyId; // thực thể đang được db theo dõi, trạng thái Available
        }

        // Người khác đổi và commit sau khi ta đã nạp bản sao.
        await using (var other = NewDb())
        {
            var copy = await other.BookCopies.SingleAsync(c => c.BookCopyId == copyId);
            copy.Status = CopyStatus.Reserved;
            await other.SaveChangesAsync();
        }

        await using var tx = await db.Database.BeginTransactionAsync();
        var locked = Assert.Single(await db.LockBookCopiesAsync([copyId]));

        Assert.Equal(CopyStatus.Reserved, locked.Status);
    }

    [Fact]
    public async Task BE_002_BR_38_ControlCase_RawLocksInOppositeOrder_DoDeadlock()
    {
        // Chứng minh mối nguy mà quy tắc "tăng dần" ngăn chặn: nếu hai giao dịch khóa A,B theo thứ tự ngược nhau
        // thì PostgreSQL phát hiện deadlock (40P01) và hủy một giao dịch.
        long a, b;
        await using (var seedDb = NewDb())
        {
            var (_, copies) = await Seed.AddBookWithCopiesAsync(seedDb, copies: 2);
            (a, b) = (copies[0].BookCopyId, copies[1].BookCopyId);
        }

        using var bothHoldFirst = new Barrier(2);

        async Task<string?> RunAsync(long first, long second)
        {
            await using var connection = new NpgsqlConnection(_connectionString);
            await connection.OpenAsync();
            await using var tx = await connection.BeginTransactionAsync();
            try
            {
                await LockRawAsync(connection, first);
                bothHoldFirst.SignalAndWait(TimeSpan.FromSeconds(10));
                await LockRawAsync(connection, second);
                await tx.CommitAsync();
                return null;
            }
            catch (PostgresException ex)
            {
                return ex.SqlState;
            }
        }

        var results = await Task.WhenAll(Task.Run(() => RunAsync(a, b)), Task.Run(() => RunAsync(b, a)));

        Assert.Contains(PostgresErrorCodes.DeadlockDetected, results);
    }

    [Fact]
    public async Task BE_002_BR_38_BR_39_ConcurrentTransactions_RequestingSameCopiesInOppositeOrder_NeverDeadlock()
    {
        long[] ids;
        await using (var seedDb = NewDb())
        {
            var (_, copies) = await Seed.AddBookWithCopiesAsync(seedDb, copies: 5);
            ids = copies.Select(c => c.BookCopyId).ToArray();
        }

        async Task WorkerAsync(IEnumerable<long> requested)
        {
            for (var i = 0; i < 25; i++)
            {
                await using var db = NewDb();
                await using var tx = await db.Database.BeginTransactionAsync();
                var locked = await db.LockBookCopiesAsync(requested);
                Assert.Equal(5, locked.Count);
                await Task.Delay(5); // giữ khóa một chút để hai bên thật sự chồng lên nhau
                await tx.CommitAsync();
            }
        }

        // Một bên xin xuôi, một bên xin ngược. Helper luôn khóa tăng dần nên không thể deadlock.
        await Task.WhenAll(
            Task.Run(() => WorkerAsync(ids)),
            Task.Run(() => WorkerAsync(ids.Reverse())),
            Task.Run(() => WorkerAsync(ids.OrderBy(_ => Guid.NewGuid()))));
    }

    private static async Task LockRawAsync(NpgsqlConnection connection, long copyId)
    {
        await using var cmd = new NpgsqlCommand("SELECT book_copy_id FROM book_copies WHERE book_copy_id = @id FOR UPDATE", connection);
        cmd.Parameters.AddWithValue("id", copyId);
        await cmd.ExecuteScalarAsync();
    }
}
