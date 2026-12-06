using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LIBERO.Api.Auditing;
using LIBERO.Api.Data;
using LIBERO.Api.Persistence;
using LIBERO.Api.Reservations;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Books;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Reservations;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LIBERO.Api.Tests.Concurrency;

/// <summary>
/// BE-311 (phần 1): bộ kiểm thử đồng thời chuyên sâu trên PostgreSQL thật cho đặt giữ sách
/// (<c>AC-04</c>, <c>AC-05</c>, <c>BR-04</c>, <c>BR-09</c>, <c>BR-14</c>, <c>BR-15</c>, <c>BR-38</c>, <c>BR-39</c>, <c>NFR-08</c>).
/// Phần 2 cho mượn/trả (<c>POST /api/loans</c>, <c>POST /api/loans/{id}/return</c>) thực hiện ở Ngày 8.
/// </summary>
[Collection(PostgresFixture.CollectionName)]
public class ReservationConcurrencyTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private const int ConcurrentReaderCount = 6;

    private string _connectionString = null!;
    private PostgresApiFactory _factory = null!;
    private readonly List<int> _readerIds = [];
    private int _librarian1Id;
    private int _librarian2Id;

    public async Task InitializeAsync()
    {
        _connectionString = await postgres.CreateMigratedDatabaseAsync();
        _factory = new PostgresApiFactory(_connectionString);

        await using var db = PostgresFixture.NewContext(_connectionString);

        for (var i = 0; i < ConcurrentReaderCount; i++)
        {
            var reader = Seed.NewUser(UserRole.Reader);
            db.Users.Add(reader);
            await db.SaveChangesAsync();
            _readerIds.Add(IdConversion.ToContract(reader.UserId));
        }

        var lib1 = Seed.NewUser(UserRole.Librarian);
        var lib2 = Seed.NewUser(UserRole.Librarian);
        db.Users.AddRange(lib1, lib2);
        await db.SaveChangesAsync();
        _librarian1Id = IdConversion.ToContract(lib1.UserId);
        _librarian2Id = IdConversion.ToContract(lib2.UserId);
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private LiberoDbContext NewDb() => PostgresFixture.NewContext(_connectionString);

    private async Task<int> AddBookAsync(int copies)
    {
        await using var db = NewDb();
        var (book, _) = await Seed.AddBookWithCopiesAsync(db, copies);
        return IdConversion.ToContract(book.BookId);
    }

    private Task<HttpResponseMessage> PostReservationAsync(HttpClient client, int bookId)
        => client.PostAsJsonAsync("/api/reservations", new CreateReservationRequest { BookId = bookId }, Web);

    private static async Task<ApiError> ReadErrorAsync(HttpResponseMessage response)
    {
        var error = await response.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.NotNull(error);
        return error;
    }

    private static async Task AssertInvariantsAsync(LiberoDbContext db, long bookId)
    {
        var book = await db.Books.SingleAsync(b => b.BookId == bookId);
        var copies = await db.BookCopies.Where(c => c.BookId == bookId).ToListAsync();
        var openReservations = await db.Reservations
            .Where(r => r.BookId == bookId && (r.Status == ReservationStatus.Pending || r.Status == ReservationStatus.Confirmed))
            .ToListAsync();

        Assert.InRange(book.AvailableCopies, 0, book.TotalCopies);
        Assert.Equal(copies.Count(c => c.Status == CopyStatus.Available), book.AvailableCopies);

        var reservedCopyIds = copies.Where(c => c.Status == CopyStatus.Reserved).Select(c => c.BookCopyId).Order().ToList();
        var openReservationCopyIds = openReservations.Select(r => r.BookCopyId).ToList();
        Assert.All(openReservationCopyIds, id => Assert.NotNull(id));
        Assert.Equal(reservedCopyIds, openReservationCopyIds.Select(id => id!.Value).Order().ToList());
    }

    private async Task MakeOverdueAsync(int reservationId)
    {
        await using var db = NewDb();
        var now = DateTimeOffset.UtcNow;
        await db.Reservations.Where(x => x.ReservationId == reservationId)
            .ExecuteUpdateAsync(u => u
                .SetProperty(x => x.ReservedAt, now.AddDays(-4))
                .SetProperty(x => x.ExpirationDate, now.AddDays(-1)));
    }

    // ================= Tranh chấp đặt giữ bản sao cuối (AC-05, BR-38, BR-39) =================

    [Fact]
    public async Task BE_311_AC_05_BR_38_BR_39_SixReadersRaceLastCopy_ExactlyOneCreated_Five409_NonNegativeStock()
    {
        var bookId = await AddBookAsync(copies: 1);
        var clients = _readerIds.Select(id => _factory.CreateClient().AsRole(UserRole.Reader, id)).ToList();

        var responses = await Concurrent.SendTogetherAsync(
            clients.Select(c => (Func<Task<HttpResponseMessage>>)(() => PostReservationAsync(c, bookId))).ToArray());

        var createdResponse = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        var created = (await createdResponse.Content.ReadFromJsonAsync<ReservationDto>(Web))!;
        Assert.Equal(ReservationStatus.Pending, created.Status);

        var conflicts = responses.Where(r => r.StatusCode != HttpStatusCode.Created).ToList();
        Assert.Equal(ConcurrentReaderCount - 1, conflicts.Count);
        foreach (var conflict in conflicts)
        {
            Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
            var err = await ReadErrorAsync(conflict);
            Assert.Contains(err.Code, new[] { ApiErrorCodes.ConcurrencyConflict, ApiErrorCodes.BookUnavailable });
        }

        await using var db = NewDb();
        var book = await db.Books.SingleAsync(b => b.BookId == bookId);
        Assert.Equal(0, book.AvailableCopies);
        await AssertInvariantsAsync(db, bookId);
    }

    [Fact]
    public async Task BE_311_AC_05_BR_38_SixReadersRaceTwoCopies_ExactlyTwoCreated_DistinctCopies_ZeroStock()
    {
        var bookId = await AddBookAsync(copies: 2);
        var clients = _readerIds.Select(id => _factory.CreateClient().AsRole(UserRole.Reader, id)).ToList();

        var responses = await Concurrent.SendTogetherAsync(
            clients.Select(c => (Func<Task<HttpResponseMessage>>)(() => PostReservationAsync(c, bookId))).ToArray());

        var createdList = responses.Where(r => r.StatusCode == HttpStatusCode.Created).ToList();
        Assert.Equal(2, createdList.Count);

        var dtos = new List<ReservationDto>(2);
        foreach (var r in createdList)
            dtos.Add((await r.Content.ReadFromJsonAsync<ReservationDto>(Web))!);
        Assert.Equal(2, dtos.Select(d => d.CopyBarcode).Distinct().Count());

        var conflicts = responses.Where(r => r.StatusCode != HttpStatusCode.Created).ToList();
        Assert.Equal(ConcurrentReaderCount - 2, conflicts.Count);
        foreach (var conflict in conflicts)
        {
            Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
            var err = await ReadErrorAsync(conflict);
            Assert.Contains(err.Code, new[] { ApiErrorCodes.ConcurrencyConflict, ApiErrorCodes.BookUnavailable });
        }

        await using var db = NewDb();
        var book = await db.Books.SingleAsync(b => b.BookId == bookId);
        Assert.Equal(0, book.AvailableCopies);
        await AssertInvariantsAsync(db, bookId);
    }

    [Fact]
    public async Task BE_311_AC_05_BR_38_BR_39_LastCopyRace_RepeatedFiveRounds_AlwaysConsistent()
    {
        for (var round = 0; round < 5; round++)
        {
            var bookId = await AddBookAsync(copies: 1);
            var clients = _readerIds.Select(id => _factory.CreateClient().AsRole(UserRole.Reader, id)).ToList();

            var responses = await Concurrent.SendTogetherAsync(
                clients.Select(c => (Func<Task<HttpResponseMessage>>)(() => PostReservationAsync(c, bookId))).ToArray());

            Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
            Assert.Equal(ConcurrentReaderCount - 1, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));

            await using var db = NewDb();
            var book = await db.Books.SingleAsync(b => b.BookId == bookId);
            Assert.Equal(0, book.AvailableCopies);
            await AssertInvariantsAsync(db, bookId);
        }
    }

    [Fact]
    public async Task BE_311_BR_39_ConcurrencyConflict_ReturnsExactVietnameseMessage()
    {
        const string expectedBr39Message =
            "Rất tiếc, cuốn sách này vừa được người khác đặt giữ trước bạn ít giây. Vui lòng chọn sách khác";

        var sawConcurrencyConflict = false;
        for (var attempt = 0; attempt < 5 && !sawConcurrencyConflict; attempt++)
        {
            var bookId = await AddBookAsync(copies: 1);
            var clients = _readerIds.Select(id => _factory.CreateClient().AsRole(UserRole.Reader, id)).ToList();

            var responses = await Concurrent.SendTogetherAsync(
                clients.Select(c => (Func<Task<HttpResponseMessage>>)(() => PostReservationAsync(c, bookId))).ToArray());

            Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
            foreach (var loser in responses.Where(r => r.StatusCode != HttpStatusCode.Created))
            {
                Assert.Equal(HttpStatusCode.Conflict, loser.StatusCode);
                var err = await ReadErrorAsync(loser);
                if (err.Code == ApiErrorCodes.ConcurrencyConflict)
                {
                    sawConcurrencyConflict = true;
                    Assert.Equal(expectedBr39Message, err.Message);
                }
                else
                {
                    Assert.Equal(ApiErrorCodes.BookUnavailable, err.Code);
                    Assert.False(string.IsNullOrWhiteSpace(err.Message));
                }
            }
        }

        Assert.True(sawConcurrencyConflict, "Kỳ vọng ít nhất một request thua đồng thời trả CONCURRENCY_CONFLICT đúng BR-39.");
    }

    // ================= Tranh chấp hủy / xác nhận / từ chối / hết hạn (AC-04, BR-09, BR-14, BR-38) =================

    [Fact]
    public async Task BE_311_AC_04_BR_09_BR_38_ConcurrentDoubleCancel_One200_One409_StockRestoredOnce()
    {
        var bookId = await AddBookAsync(copies: 1);
        var readerClient1 = _factory.CreateClient().AsRole(UserRole.Reader, _readerIds[0]);
        var readerClient2 = _factory.CreateClient().AsRole(UserRole.Reader, _readerIds[0]);

        var created = (await (await PostReservationAsync(readerClient1, bookId)).Content.ReadFromJsonAsync<ReservationDto>(Web))!;

        var responses = await Concurrent.SendTogetherAsync(
            () => readerClient1.DeleteAsync($"/api/reservations/{created.ReservationId}/cancel"),
            () => readerClient2.DeleteAsync($"/api/reservations/{created.ReservationId}/cancel"));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        var conflict = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(ApiErrorCodes.ReservationNotActionable, (await ReadErrorAsync(conflict)).Code);

        await using var db = NewDb();
        var book = await db.Books.SingleAsync(b => b.BookId == bookId);
        Assert.Equal(1, book.AvailableCopies);
        var row = await db.Reservations.SingleAsync(r => r.ReservationId == created.ReservationId);
        Assert.Equal(ReservationStatus.Cancelled, row.Status);
        await AssertInvariantsAsync(db, bookId);
    }

    [Fact]
    public async Task BE_311_AC_04_BR_09_BR_38_ConcurrentDoubleReject_One200_One409_StockRestoredOnce()
    {
        var bookId = await AddBookAsync(copies: 1);
        var readerClient = _factory.CreateClient().AsRole(UserRole.Reader, _readerIds[0]);
        var l1 = _factory.CreateClient().AsRole(UserRole.Librarian, _librarian1Id);
        var l2 = _factory.CreateClient().AsRole(UserRole.Librarian, _librarian2Id);

        var created = (await (await PostReservationAsync(readerClient, bookId)).Content.ReadFromJsonAsync<ReservationDto>(Web))!;

        var responses = await Concurrent.SendTogetherAsync(
            () => l1.PutAsync($"/api/reservations/{created.ReservationId}/reject", null),
            () => l2.PutAsync($"/api/reservations/{created.ReservationId}/reject", null));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        var conflict = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(ApiErrorCodes.ReservationNotActionable, (await ReadErrorAsync(conflict)).Code);

        await using var db = NewDb();
        var book = await db.Books.SingleAsync(b => b.BookId == bookId);
        Assert.Equal(1, book.AvailableCopies);
        var audits = await db.AuditLogs
            .Where(a => a.EntityType == "Reservation" && a.EntityId == created.ReservationCode && a.Action == AuditActions.ReservationRejected)
            .ToListAsync();
        Assert.Single(audits);
        await AssertInvariantsAsync(db, bookId);
    }

    [Fact]
    public async Task BE_311_AC_04_BR_14_BR_38_ConcurrentDoubleConfirm_One200_One409_SingleAuditAndNotification()
    {
        var bookId = await AddBookAsync(copies: 1);
        var readerClient = _factory.CreateClient().AsRole(UserRole.Reader, _readerIds[0]);
        var l1 = _factory.CreateClient().AsRole(UserRole.Librarian, _librarian1Id);
        var l2 = _factory.CreateClient().AsRole(UserRole.Librarian, _librarian2Id);

        var created = (await (await PostReservationAsync(readerClient, bookId)).Content.ReadFromJsonAsync<ReservationDto>(Web))!;

        var responses = await Concurrent.SendTogetherAsync(
            () => l1.PutAsync($"/api/reservations/{created.ReservationId}/confirm", null),
            () => l2.PutAsync($"/api/reservations/{created.ReservationId}/confirm", null));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        var conflict = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(ApiErrorCodes.ReservationNotActionable, (await ReadErrorAsync(conflict)).Code);

        await using var db = NewDb();
        var row = await db.Reservations.SingleAsync(r => r.ReservationId == created.ReservationId);
        Assert.Equal(ReservationStatus.Confirmed, row.Status);
        var audits = await db.AuditLogs
            .Where(a => a.EntityType == "Reservation" && a.EntityId == created.ReservationCode && a.Action == AuditActions.ReservationConfirmed)
            .ToListAsync();
        Assert.Single(audits);
        var readerNotifications = await db.Notifications
            .Where(n => n.UserId == _readerIds[0] && n.TargetRefId == created.ReservationCode)
            .ToListAsync();
        Assert.Single(readerNotifications);
        await AssertInvariantsAsync(db, bookId);
    }

    [Fact]
    public async Task BE_311_AC_04_BR_09_BR_38_ConcurrentCancelAndReject_One200_One409_StockRestoredOnce()
    {
        var bookId = await AddBookAsync(copies: 1);
        var readerClient = _factory.CreateClient().AsRole(UserRole.Reader, _readerIds[0]);
        var librarianClient = _factory.CreateClient().AsRole(UserRole.Librarian, _librarian1Id);

        var created = (await (await PostReservationAsync(readerClient, bookId)).Content.ReadFromJsonAsync<ReservationDto>(Web))!;

        var responses = await Concurrent.SendTogetherAsync(
            () => readerClient.DeleteAsync($"/api/reservations/{created.ReservationId}/cancel"),
            () => librarianClient.PutAsync($"/api/reservations/{created.ReservationId}/reject", null));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        var conflict = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(ApiErrorCodes.ReservationNotActionable, (await ReadErrorAsync(conflict)).Code);

        await using var db = NewDb();
        var book = await db.Books.SingleAsync(b => b.BookId == bookId);
        Assert.Equal(1, book.AvailableCopies);
        var row = await db.Reservations.SingleAsync(r => r.ReservationId == created.ReservationId);
        Assert.Contains(row.Status, new[] { ReservationStatus.Cancelled, ReservationStatus.Rejected });
        await AssertInvariantsAsync(db, bookId);
    }

    [Fact]
    public async Task BE_311_AC_04_BR_04_BR_38_ConcurrentExpireAndCancel_NoDeadlock_ConsistentStock()
    {
        var bookId = await AddBookAsync(copies: 1);
        var readerClient = _factory.CreateClient().AsRole(UserRole.Reader, _readerIds[0]);
        var created = (await (await PostReservationAsync(readerClient, bookId)).Content.ReadFromJsonAsync<ReservationDto>(Web))!;
        await MakeOverdueAsync(created.ReservationId);

        var outcomes = await Concurrent.RunTogetherAsync<object?>(
            async () =>
            {
                await using var scope = _factory.Services.CreateAsyncScope();
                var svc = scope.ServiceProvider.GetRequiredService<ReservationService>();
                var expired = await svc.ExpireDueAsync();
                Assert.True(expired.IsSuccess);
                return expired.Value;
            },
            async () => await readerClient.DeleteAsync($"/api/reservations/{created.ReservationId}/cancel"));

        var cancelResponse = Assert.IsType<HttpResponseMessage>(outcomes[1]);
        Assert.Equal(HttpStatusCode.Conflict, cancelResponse.StatusCode);
        Assert.Equal(ApiErrorCodes.ReservationNotActionable, (await ReadErrorAsync(cancelResponse)).Code);

        await using var db = NewDb();
        var row = await db.Reservations.SingleAsync(r => r.ReservationId == created.ReservationId);
        Assert.Equal(ReservationStatus.Expired, row.Status);
        var book = await db.Books.SingleAsync(b => b.BookId == bookId);
        Assert.Equal(1, book.AvailableCopies);
        await AssertInvariantsAsync(db, bookId);
    }

    [Fact]
    public async Task BE_311_AC_04_BR_04_BR_38_ConcurrentExpireAndConfirm_NoDeadlock_ConsistentStock()
    {
        var bookId = await AddBookAsync(copies: 1);
        var readerClient = _factory.CreateClient().AsRole(UserRole.Reader, _readerIds[0]);
        var librarianClient = _factory.CreateClient().AsRole(UserRole.Librarian, _librarian1Id);
        var created = (await (await PostReservationAsync(readerClient, bookId)).Content.ReadFromJsonAsync<ReservationDto>(Web))!;
        await MakeOverdueAsync(created.ReservationId);

        var outcomes = await Concurrent.RunTogetherAsync<object?>(
            async () =>
            {
                await using var scope = _factory.Services.CreateAsyncScope();
                var svc = scope.ServiceProvider.GetRequiredService<ReservationService>();
                var expired = await svc.ExpireDueAsync();
                Assert.True(expired.IsSuccess);
                return expired.Value;
            },
            async () => await librarianClient.PutAsync($"/api/reservations/{created.ReservationId}/confirm", null));

        var confirmResponse = Assert.IsType<HttpResponseMessage>(outcomes[1]);
        Assert.Equal(HttpStatusCode.Conflict, confirmResponse.StatusCode);
        Assert.Equal(ApiErrorCodes.ReservationNotActionable, (await ReadErrorAsync(confirmResponse)).Code);

        await using var db = NewDb();
        var row = await db.Reservations.SingleAsync(r => r.ReservationId == created.ReservationId);
        Assert.Equal(ReservationStatus.Expired, row.Status);
        var book = await db.Books.SingleAsync(b => b.BookId == bookId);
        Assert.Equal(1, book.AvailableCopies);
        await AssertInvariantsAsync(db, bookId);
    }
}

