using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Persistence;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Books;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Users;
using Npgsql;
using Xunit;

namespace LIBERO.Api.Tests.Catalog;

/// <summary>
/// BE-201: kiểm thử tích hợp trên PostgreSQL thật cho <c>GET /api/categories</c> và
/// <c>GET /api/books/search</c> (FR-CAT-01/02/03/05, BR-08, BR-21, NFR-02, CONTRACT_MAPPING #13 &amp; #20).
/// </summary>
[Collection(PostgresFixture.CollectionName)]
public class CatalogEndpointsTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private string _connectionString = null!;
    private PostgresApiFactory _factory = null!;
    private int _readerId;
    private int _librarianId;
    private int _adminId;
    private Category _cnttCategory = null!;
    private Category _kinhTeCategory = null!;
    private Category _inactiveCategory = null!;

    public async Task InitializeAsync()
    {
        _connectionString = await postgres.CreateMigratedDatabaseAsync();
        _factory = new PostgresApiFactory(_connectionString);

        await using var db = PostgresFixture.NewContext(_connectionString);

        var reader = Seed.NewUser(UserRole.Reader);
        var librarian = Seed.NewUser(UserRole.Librarian);
        var admin = Seed.NewUser(UserRole.Admin);
        db.Users.AddRange(reader, librarian, admin);

        _cnttCategory = new Category { CategoryName = "Công nghệ thông tin", Description = "Lập trình & hệ thống", IsActive = true };
        _kinhTeCategory = new Category { CategoryName = "Kinh tế", Description = "Quản trị & tài chính", IsActive = true };
        _inactiveCategory = new Category { CategoryName = "Lưu trữ cũ", Description = "Đã ngừng dùng", IsActive = false };
        db.Categories.AddRange(_cnttCategory, _kinhTeCategory, _inactiveCategory);
        await db.SaveChangesAsync();

        _readerId = IdConversion.ToContract(reader.UserId);
        _librarianId = IdConversion.ToContract(librarian.UserId);
        _adminId = IdConversion.ToContract(admin.UserId);

        await Seed.AddCatalogBookAsync(db,
            title: "Giải thuật và Lập trình",
            isbn: "978-604-0-00101-1",
            authorName: "Đỗ Xuân Lôi",
            category: _cnttCategory,
            totalCopies: 6,
            availableCopies: 4, // biên Available (> 3)
            callNumber: "005.1 DO");

        await Seed.AddCatalogBookAsync(db,
            title: "Clean Code",
            isbn: "9780132350884",
            authorName: "Robert C. Martin",
            category: _cnttCategory,
            totalCopies: 5,
            availableCopies: 3, // biên trên Limited (1..3)
            callNumber: "005.1 MAR");

        await Seed.AddCatalogBookAsync(db,
            title: "Kinh tế học vi mô",
            isbn: "978-604-1-12345-6",
            authorName: "Nguyễn Văn Ngọc",
            category: _kinhTeCategory,
            totalCopies: 4,
            availableCopies: 1, // biên dưới Limited (1..3)
            callNumber: "338.5 NGO");

        await Seed.AddCatalogBookAsync(db,
            title: "Database System Concepts",
            isbn: "9780078022159",
            authorName: "Abraham Silberschatz",
            category: _cnttCategory,
            totalCopies: 3,
            availableCopies: 0, // Unavailable (= 0)
            callNumber: "005.74 SIL");

        await Seed.AddCatalogBookAsync(db,
            title: "Sách Ngừng Lưu Hành",
            isbn: "978-0-00-000001-0",
            authorName: "Tác giả Ẩn",
            category: _cnttCategory,
            totalCopies: 5,
            availableCopies: 5,
            callNumber: "999.0 AN",
            isActive: false);
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    // ================= GET /api/categories (#20) =================

    [Fact]
    public async Task BE_201_Categories_WithoutToken_Returns401ApiError()
    {
        var response = await _factory.CreateClient().GetAsync("/api/categories");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.NotNull(error);
        Assert.Equal(401, error.Status);
    }

    [Fact]
    public async Task BE_201_Categories_AdminRole_Returns403Forbidden()
    {
        var response = await _factory.CreateClient().AsRole(UserRole.Admin, _adminId).GetAsync("/api/categories");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task BE_201_D_06_Categories_ReaderAndLibrarian_ReturnsOnlyActiveCategories()
    {
        foreach (var (role, userId) in new[] { (UserRole.Reader, _readerId), (UserRole.Librarian, _librarianId) })
        {
            var response = await _factory.CreateClient().AsRole(role, userId).GetAsync("/api/categories");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var items = await response.Content.ReadFromJsonAsync<CategoryDto[]>(Web);
            Assert.NotNull(items);
            Assert.Equal(2, items.Length);
            Assert.DoesNotContain(items, c => c.CategoryName == "Lưu trữ cũ");
            Assert.Contains(items, c => c.CategoryId == IdConversion.ToContract(_cnttCategory.CategoryId) && c.CategoryName == "Công nghệ thông tin");
            Assert.Contains(items, c => c.CategoryId == IdConversion.ToContract(_kinhTeCategory.CategoryId) && c.CategoryName == "Kinh tế");
        }
    }

    // ================= GET /api/books/search (#13) =================

    [Fact]
    public async Task BE_201_SearchBooks_WithoutToken_Returns401_AndAdmin_Returns403()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync("/api/books/search")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _factory.CreateClient().AsRole(UserRole.Admin, _adminId).GetAsync("/api/books/search")).StatusCode);
    }

    [Theory]
    [InlineData("?page=0", "Page")]
    [InlineData("?pageSize=0", "PageSize")]
    [InlineData("?pageSize=101", "PageSize")]
    [InlineData("?categoryId=0", "CategoryId")]
    [InlineData("?status=99", "Status")]
    public async Task BE_201_BR_45_SearchBooks_InvalidQuery_Returns400WithFieldErrors(string queryString, string expectedField)
    {
        var response = await _factory.CreateClient()
            .AsRole(UserRole.Reader, _readerId)
            .GetAsync($"/api/books/search{queryString}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.NotNull(error);
        Assert.Equal(ApiErrorCodes.ValidationFailed, error.Code);
        Assert.NotNull(error.FieldErrors);
        Assert.True(error.FieldErrors.ContainsKey(expectedField), $"Thiếu FieldErrors.{expectedField}");
    }

    [Fact]
    public async Task BE_201_BR_21_SearchBooks_HidesInactiveBooksFromReader_ShowsThemToLibrarian()
    {
        var readerRes = await _factory.CreateClient()
            .AsRole(UserRole.Reader, _readerId)
            .GetFromJsonAsync<PagedResult<BookSummaryDto>>("/api/books/search", Web);

        var librarianRes = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .GetFromJsonAsync<PagedResult<BookSummaryDto>>("/api/books/search", Web);

        Assert.NotNull(readerRes);
        Assert.Equal(4, readerRes.TotalCount);
        Assert.DoesNotContain(readerRes.Items, b => b.Title == "Sách Ngừng Lưu Hành");

        Assert.NotNull(librarianRes);
        Assert.Equal(5, librarianRes.TotalCount);
        Assert.Contains(librarianRes.Items, b => b.Title == "Sách Ngừng Lưu Hành");
    }

    [Theory]
    [InlineData("giai thuat", "Giải thuật và Lập trình")]              // bỏ dấu & thường
    [InlineData("GIẢI THUẬT", "Giải thuật và Lập trình")]              // hoa & có dấu
    [InlineData("do xuan loi", "Giải thuật và Lập trình")]             // tác giả có đ/Đ
    [InlineData("005.1 mar", "Clean Code")]                            // ký hiệu phân loại
    [InlineData("9786040001011", "Giải thuật và Lập trình")]           // DB lưu có gạch, tìm không gạch
    [InlineData("978-0-13-235088-4", "Clean Code")]                    // DB lưu không gạch, tìm có gạch
    public async Task BE_201_FR_CAT_01_SearchBooks_MatchesAccentInsensitiveTitleAuthorCallNumberAndIsbn(
        string keyword, string expectedTitle)
    {
        var url = $"/api/books/search?query={Uri.EscapeDataString(keyword)}";
        var result = await _factory.CreateClient()
            .AsRole(UserRole.Reader, _readerId)
            .GetFromJsonAsync<PagedResult<BookSummaryDto>>(url, Web);

        Assert.NotNull(result);
        Assert.Single(result.Items);
        Assert.Equal(expectedTitle, result.Items[0].Title);
    }

    [Fact]
    public async Task BE_201_FR_CAT_02_FR_CAT_05_BR_08_SearchBooks_FiltersByCategoryAndAvailabilityStatusBoundaries()
    {
        var client = _factory.CreateClient().AsRole(UserRole.Reader, _readerId);

        // Available: N > 3 (chỉ "Giải thuật và Lập trình", N = 4)
        var available = await client.GetFromJsonAsync<PagedResult<BookSummaryDto>>("/api/books/search?status=Available", Web);
        Assert.NotNull(available);
        Assert.Single(available.Items);
        Assert.Equal("Giải thuật và Lập trình", available.Items[0].Title);
        Assert.Equal(BookAvailabilityStatus.Available, available.Items[0].AvailabilityStatus);
        Assert.Equal("Đỗ Xuân Lôi", available.Items[0].AuthorName);

        // Limited: 1 <= N <= 3 (biên N=3 Clean Code, biên N=1 Kinh tế học vi mô)
        var limited = await client.GetFromJsonAsync<PagedResult<BookSummaryDto>>("/api/books/search?status=Limited", Web);
        Assert.NotNull(limited);
        Assert.Equal(2, limited.TotalCount);
        Assert.All(limited.Items, b => Assert.Equal(BookAvailabilityStatus.Limited, b.AvailabilityStatus));

        // Unavailable: N = 0 (Database System Concepts)
        var unavailable = await client.GetFromJsonAsync<PagedResult<BookSummaryDto>>("/api/books/search?status=Unavailable", Web);
        Assert.NotNull(unavailable);
        Assert.Single(unavailable.Items);
        Assert.Equal("Database System Concepts", unavailable.Items[0].Title);
        Assert.Equal(BookAvailabilityStatus.Unavailable, unavailable.Items[0].AvailabilityStatus);

        // Kết hợp lọc CategoryId + Status
        var filtered = await client.GetFromJsonAsync<PagedResult<BookSummaryDto>>(
            $"/api/books/search?categoryId={_kinhTeCategory.CategoryId}&status=Limited", Web);
        Assert.NotNull(filtered);
        Assert.Single(filtered.Items);
        Assert.Equal("Kinh tế học vi mô", filtered.Items[0].Title);
    }

    [Fact]
    public async Task BE_201_FR_CAT_03_SearchBooks_PaginatesCorrectly()
    {
        var client = _factory.CreateClient().AsRole(UserRole.Reader, _readerId);

        var page1 = await client.GetFromJsonAsync<PagedResult<BookSummaryDto>>("/api/books/search?page=1&pageSize=2", Web);
        var page2 = await client.GetFromJsonAsync<PagedResult<BookSummaryDto>>("/api/books/search?page=2&pageSize=2", Web);

        Assert.NotNull(page1);
        Assert.NotNull(page2);
        Assert.Equal(4, page1.TotalCount);
        Assert.Equal(1, page1.Page);
        Assert.Equal(2, page1.PageSize);
        Assert.Equal(2, page1.Items.Count);
        Assert.Equal(2, page2.Items.Count);
        Assert.Empty(page1.Items.Select(x => x.BookId).Intersect(page2.Items.Select(x => x.BookId)));
    }

    [Fact]
    public async Task BE_201_SearchBooks_LargePage_DoesNotOverflowOffset_ReturnsEmptyPage()
    {
        var result = await _factory.CreateClient()
            .AsRole(UserRole.Reader, _readerId)
            .GetFromJsonAsync<PagedResult<BookSummaryDto>>("/api/books/search?page=2147483647&pageSize=100", Web);

        Assert.NotNull(result);
        Assert.Equal(4, result.TotalCount);
        Assert.Equal(int.MaxValue, result.Page);
        Assert.Empty(result.Items);
    }

    [Fact]
    public async Task BE_201_FR_CAT_01_TriggerPopulatesSearchText_ForMultipleAuthors_AndAuthorRename_AndNonIsbnSpacing()
    {
        // Thêm sách KHÔNG truyền SearchText + có 2 tác giả, và một sách có chữ dính liền "Thelord"
        await using (var db = PostgresFixture.NewContext(_connectionString))
        {
            var a1 = new Author { AuthorName = "Tác Giả Một" };
            var a2 = new Author { AuthorName = "Nguyễn Đồng Tác Giả" };
            db.Authors.AddRange(a1, a2);

            var book = new Book
            {
                Title = "Thiết kế Hệ thống",
                Isbn = "978-604-9-99999-1",
                CategoryId = _cnttCategory.CategoryId,
                TotalCopies = 5,
                AvailableCopies = 5,
                IsActive = true
                // Cố ý không set SearchText: trigger DB phải tự điền!
            };
            book.BookAuthors.Add(new BookAuthor { Author = a1, AuthorOrder = 1 });
            book.BookAuthors.Add(new BookAuthor { Author = a2, AuthorOrder = 2 });

            var thelord = new Book
            {
                Title = "Thelord Chronicle",
                Isbn = "9786049999992",
                CategoryId = _cnttCategory.CategoryId,
                TotalCopies = 4,
                AvailableCopies = 4,
                IsActive = true
            };
            thelord.BookAuthors.Add(new BookAuthor { Author = a1, AuthorOrder = 1 });

            db.Books.AddRange(book, thelord);
            await db.SaveChangesAsync();
        }

        var client = _factory.CreateClient().AsRole(UserRole.Reader, _readerId);

        // Tìm được theo tác giả thứ 2 (không dấu)
        var byCoAuthor = await client.GetFromJsonAsync<PagedResult<BookSummaryDto>>(
            "/api/books/search?query=" + Uri.EscapeDataString("nguyen dong tac gia"), Web);
        Assert.NotNull(byCoAuthor);
        var matched = Assert.Single(byCoAuthor.Items);
        Assert.Equal("Thiết kế Hệ thống", matched.Title);

        // Đổi tên tác giả trong DB → trigger tự làm mới search_text
        await using (var conn = new NpgsqlConnection(_connectionString))
        {
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand("UPDATE authors SET author_name = 'Trần Tên Mới' WHERE author_name = 'Nguyễn Đồng Tác Giả';", conn);
            await cmd.ExecuteNonQueryAsync();
        }

        var byRenamedAuthor = await client.GetFromJsonAsync<PagedResult<BookSummaryDto>>(
            "/api/books/search?query=" + Uri.EscapeDataString("tran ten moi"), Web);
        Assert.NotNull(byRenamedAuthor);
        Assert.Single(byRenamedAuthor.Items);

        // Từ khóa không phải ISBN ("the lord") không được sinh pattern %thelord%
        var nonIsbn = await client.GetFromJsonAsync<PagedResult<BookSummaryDto>>(
            "/api/books/search?query=" + Uri.EscapeDataString("the lord"), Web);
        Assert.NotNull(nonIsbn);
        Assert.Empty(nonIsbn.Items);
    }

    [Fact]
    public async Task BE_201_NFR_02_GinIndexExists_AndSearchCompletesUnderTwoSeconds()
    {
        await using (var conn = new NpgsqlConnection(_connectionString))
        {
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(
                "SELECT indexdef FROM pg_indexes WHERE schemaname = 'public' AND tablename = 'books' AND indexname = 'ix_books_search_text_gin';",
                conn);
            var indexDef = (string?)await cmd.ExecuteScalarAsync();
            Assert.NotNull(indexDef);
            Assert.Contains("USING gin", indexDef, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("gin_trgm_ops", indexDef, StringComparison.OrdinalIgnoreCase);
        }

        // Thêm 500 đầu sách vào DB để kiểm tra tìm kiếm vẫn dưới ngưỡng 2 giây (NFR-02).
        await using (var db = PostgresFixture.NewContext(_connectionString))
        {
            var author = new Author { AuthorName = "Tác giả Hàng Loạt" };
            db.Authors.Add(author);
            await db.SaveChangesAsync();

            var batch = new List<Book>(500);
            for (var i = 0; i < 500; i++)
            {
                var title = $"Tài liệu chuyên ngành số {i:D4}";
                var isbn = $"9789999{i:D6}";
                var b = new Book
                {
                    Title = title,
                    Isbn = isbn,
                    CategoryId = _cnttCategory.CategoryId,
                    TotalCopies = 4,
                    AvailableCopies = 4,
                    IsActive = true,
                    SearchText = TextNormalizer.BuildBookSearchText(title, isbn, author.AuthorName, $"005.{i}")
                };
                b.BookAuthors.Add(new BookAuthor { AuthorId = author.AuthorId, AuthorOrder = 1 });
                batch.Add(b);
            }
            db.Books.AddRange(batch);
            await db.SaveChangesAsync();
        }

        var client = _factory.CreateClient().AsRole(UserRole.Reader, _readerId);
        var sw = Stopwatch.StartNew();
        var result = await client.GetFromJsonAsync<PagedResult<BookSummaryDto>>(
            "/api/books/search?query=" + Uri.EscapeDataString("chuyên ngành số 0450"), Web);
        sw.Stop();

        Assert.NotNull(result);
        Assert.Single(result.Items);
        Assert.Equal("Tài liệu chuyên ngành số 0450", result.Items[0].Title);
        Assert.True(sw.ElapsedMilliseconds < 2000, $"Thời gian tìm kiếm {sw.ElapsedMilliseconds}ms vượt ngưỡng 2000ms (NFR-02).");
    }
}
