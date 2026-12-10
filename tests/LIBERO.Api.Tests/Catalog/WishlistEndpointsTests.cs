using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LIBERO.Api.Data;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Persistence;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Books;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LIBERO.Api.Tests.Catalog;

/// <summary>
/// BE-207 (#27, #28, #29 &amp; #14 <c>IsWishlisted</c>): <c>POST / DELETE /api/wishlist/{bookId}</c>,
/// <c>GET /api/wishlist</c> và trường <c>BookDetailDto.IsWishlisted</c> trên PostgreSQL thật
/// (FR-WISH-01/02, BR-21, BR-32, BR-40, BR-41..45, UC-08).
/// </summary>
[Collection(PostgresFixture.CollectionName)]
public class WishlistEndpointsTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private string _connectionString = null!;
    private PostgresApiFactory _factory = null!;
    private int _readerAId;
    private int _readerBId;
    private int _lockedReaderId;
    private int _librarianId;
    private int _adminId;
    private Category _category = null!;
    private int _book1Id;
    private int _book2Id;
    private int _book3Id;
    private int _inactiveBookId;

    public async Task InitializeAsync()
    {
        _connectionString = await postgres.CreateMigratedDatabaseAsync();
        _factory = new PostgresApiFactory(_connectionString);

        await using var db = NewDb();
        var readerA = Seed.NewUser(UserRole.Reader);
        var readerB = Seed.NewUser(UserRole.Reader);
        var lockedReader = Seed.NewUser(UserRole.Reader);
        lockedReader.Status = UserStatus.Locked;
        lockedReader.LockReason = "Khóa kiểm thử BE-207";
        lockedReader.LockedAt = DateTimeOffset.UtcNow;
        var librarian = Seed.NewUser(UserRole.Librarian);
        var admin = Seed.NewUser(UserRole.Admin);
        db.Users.AddRange(readerA, readerB, lockedReader, librarian, admin);

        _category = new Category { CategoryName = "Văn học", IsActive = true };
        db.Categories.Add(_category);
        await db.SaveChangesAsync();

        _readerAId = IdConversion.ToContract(readerA.UserId);
        _readerBId = IdConversion.ToContract(readerB.UserId);
        _lockedReaderId = IdConversion.ToContract(lockedReader.UserId);
        _librarianId = IdConversion.ToContract(librarian.UserId);
        _adminId = IdConversion.ToContract(admin.UserId);

        var b1 = await Seed.AddCatalogBookAsync(db, "Đắc nhân tâm", "978-604-0-10001-1", "Dale Carnegie", _category, 4, 4);
        var b2 = await Seed.AddCatalogBookAsync(db, "Nhà giả kim", "978-604-0-10002-2", "Paulo Coelho", _category, 3, 2);
        var b3 = await Seed.AddCatalogBookAsync(db, "Tuổi trẻ đáng giá bao nhiêu", "978-604-0-10003-3", "Rosie Nguyễn", _category, 2, 0);
        var bInactive = await Seed.AddCatalogBookAsync(db, "Sách ngừng lưu hành", "978-604-0-10004-4", "Ẩn danh", _category, 1, 1, isActive: false);

        _book1Id = IdConversion.ToContract(b1.BookId);
        _book2Id = IdConversion.ToContract(b2.BookId);
        _book3Id = IdConversion.ToContract(b3.BookId);
        _inactiveBookId = IdConversion.ToContract(bInactive.BookId);
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private LiberoDbContext NewDb() => PostgresFixture.NewContext(_connectionString);

    private HttpClient ReaderA() => _factory.CreateClient().AsRole(UserRole.Reader, _readerAId);
    private HttpClient ReaderB() => _factory.CreateClient().AsRole(UserRole.Reader, _readerBId);

    [Fact]
    public async Task BE_207_BR_32_BR_41_D_27_AuthAndRoleChecks_AllWishlistEndpoints()
    {
        var anon = _factory.CreateClient().Anonymous();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/wishlist")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.PostAsync($"/api/wishlist/{_book1Id}", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.DeleteAsync($"/api/wishlist/{_book1Id}")).StatusCode);

        foreach (var (role, id) in new[] { (UserRole.Librarian, _librarianId), (UserRole.Admin, _adminId) })
        {
            var client = _factory.CreateClient().AsRole(role, id);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/wishlist")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync($"/api/wishlist/{_book1Id}", null)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.DeleteAsync($"/api/wishlist/{_book1Id}")).StatusCode);
        }

        var locked = _factory.CreateClient().AsRole(UserRole.Reader, _lockedReaderId);
        foreach (var resp in new[]
                 {
                     await locked.GetAsync("/api/wishlist"),
                     await locked.PostAsync($"/api/wishlist/{_book1Id}", null),
                     await locked.DeleteAsync($"/api/wishlist/{_book1Id}")
                 })
        {
            Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
            var err = await resp.Content.ReadFromJsonAsync<ApiError>(Web);
            Assert.Equal(ApiErrorCodes.AccountLocked, err?.Code);
        }
    }

    [Theory]
    [InlineData("/api/wishlist?page=0", "Page")]
    [InlineData("/api/wishlist?pageSize=0", "PageSize")]
    [InlineData("/api/wishlist?pageSize=101", "PageSize")]
    public async Task BE_207_BR_45_GetWishlist_InvalidPaging_Returns400WithFieldErrors(string url, string expectedField)
    {
        var response = await ReaderA().GetAsync(url);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.Equal(ApiErrorCodes.ValidationFailed, error?.Code);
        Assert.NotNull(error?.FieldErrors);
        Assert.True(error.FieldErrors.ContainsKey(expectedField));
    }

    [Fact]
    public async Task BE_207_FR_WISH_01_BR_43_AddAndDelete_InvalidOrNonExistentBook_Returns404()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await ReaderA().PostAsync("/api/wishlist/0", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ReaderA().PostAsync("/api/wishlist/999999", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ReaderA().PostAsync($"/api/wishlist/{_inactiveBookId}", null)).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await ReaderA().DeleteAsync("/api/wishlist/0")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ReaderA().DeleteAsync("/api/wishlist/999999")).StatusCode);
    }

    [Fact]
    public async Task BE_207_UC_08_AddDuplicate_AndDeleteNonExistentEntry_AreIdempotent204()
    {
        // Thêm trùng bỏ qua (UC-08 [E2], BR-40)
        Assert.Equal(HttpStatusCode.NoContent, (await ReaderA().PostAsync($"/api/wishlist/{_book1Id}", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await ReaderA().PostAsync($"/api/wishlist/{_book1Id}", null)).StatusCode);

        // Concurrent duplicate POST → vẫn 204 và chỉ có đúng 1 dòng
        var concurrentAdds = await Concurrent.SendTogetherAsync(
            () => ReaderA().PostAsync($"/api/wishlist/{_book2Id}", null),
            () => ReaderA().PostAsync($"/api/wishlist/{_book2Id}", null));
        Assert.All(concurrentAdds, r => Assert.Equal(HttpStatusCode.NoContent, r.StatusCode));

        await using (var db = NewDb())
        {
            var dbReaderA = IdConversion.ToDb(_readerAId);
            Assert.Equal(2, await db.Wishlists.CountAsync(w => w.UserId == dbReaderA));
        }

        // Xóa khi chưa có trong wishlist = 204
        Assert.Equal(HttpStatusCode.NoContent, (await ReaderA().DeleteAsync($"/api/wishlist/{_book3Id}")).StatusCode);

        // Xóa sách đã lưu = 204 và mất khỏi danh sách
        Assert.Equal(HttpStatusCode.NoContent, (await ReaderA().DeleteAsync($"/api/wishlist/{_book1Id}")).StatusCode);

        var list = await (await ReaderA().GetAsync("/api/wishlist")).Content.ReadFromJsonAsync<PagedResult<BookSummaryDto>>(Web);
        Assert.NotNull(list);
        var remaining = Assert.Single(list.Items);
        Assert.Equal(_book2Id, remaining.BookId);
    }

    [Fact]
    public async Task BE_207_FR_WISH_02_BR_21_BR_32_GetWishlist_PagesNewestFirst_HidesInactive_AndIsolatesReaders()
    {
        var t1 = new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
        await using (var db = NewDb())
        {
            var dbReaderA = IdConversion.ToDb(_readerAId);
            var dbReaderB = IdConversion.ToDb(_readerBId);
            db.Wishlists.AddRange(
                new Wishlist { UserId = dbReaderA, BookId = IdConversion.ToDb(_book1Id), CreatedAt = t1 },
                new Wishlist { UserId = dbReaderA, BookId = IdConversion.ToDb(_book2Id), CreatedAt = t1.AddHours(1) },
                new Wishlist { UserId = dbReaderA, BookId = IdConversion.ToDb(_book3Id), CreatedAt = t1.AddHours(2) },
                new Wishlist { UserId = dbReaderA, BookId = IdConversion.ToDb(_inactiveBookId), CreatedAt = t1.AddHours(3) },
                new Wishlist { UserId = dbReaderB, BookId = IdConversion.ToDb(_book1Id), CreatedAt = t1.AddHours(4) });
            await db.SaveChangesAsync();
        }

        var page1 = await (await ReaderA().GetAsync("/api/wishlist?page=1&pageSize=2")).Content.ReadFromJsonAsync<PagedResult<BookSummaryDto>>(Web);
        Assert.NotNull(page1);
        Assert.Equal(3, page1.TotalCount); // không tính _inactiveBookId
        Assert.Equal(2, page1.Items.Count);
        Assert.Equal(_book3Id, page1.Items[0].BookId);
        Assert.Equal(_book2Id, page1.Items[1].BookId);

        var page2 = await (await ReaderA().GetAsync("/api/wishlist?page=2&pageSize=2")).Content.ReadFromJsonAsync<PagedResult<BookSummaryDto>>(Web);
        Assert.NotNull(page2);
        var last = Assert.Single(page2.Items);
        Assert.Equal(_book1Id, last.BookId);

        // Reader B chỉ thấy danh sách của mình; xóa từ một cuốn đang ẩn vẫn xóa được 204
        var listB = await (await ReaderB().GetAsync("/api/wishlist")).Content.ReadFromJsonAsync<PagedResult<BookSummaryDto>>(Web);
        Assert.NotNull(listB);
        Assert.Equal(_book1Id, Assert.Single(listB.Items).BookId);
        Assert.Equal(HttpStatusCode.NoContent, (await ReaderA().DeleteAsync($"/api/wishlist/{_inactiveBookId}")).StatusCode);
    }

    [Fact]
    public async Task BE_207_FR_CAT_04_BookDetail_PopulatesIsWishlistedPerReader_AndNullForLibrarian()
    {
        Assert.Equal(HttpStatusCode.NoContent, (await ReaderA().PostAsync($"/api/wishlist/{_book1Id}", null)).StatusCode);

        var detailReaderA1 = await (await ReaderA().GetAsync($"/api/books/{_book1Id}")).Content.ReadFromJsonAsync<BookDetailDto>(Web);
        var detailReaderA2 = await (await ReaderA().GetAsync($"/api/books/{_book2Id}")).Content.ReadFromJsonAsync<BookDetailDto>(Web);
        var detailReaderB1 = await (await ReaderB().GetAsync($"/api/books/{_book1Id}")).Content.ReadFromJsonAsync<BookDetailDto>(Web);
        var detailLibrarian = await (await _factory.CreateClient().AsRole(UserRole.Librarian, _librarianId).GetAsync($"/api/books/{_book1Id}"))
            .Content.ReadFromJsonAsync<BookDetailDto>(Web);

        Assert.True(detailReaderA1?.IsWishlisted);
        Assert.False(detailReaderA2?.IsWishlisted);
        Assert.False(detailReaderB1?.IsWishlisted);
        Assert.Null(detailLibrarian?.IsWishlisted);
    }
}
