using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LIBERO.Api.Auditing;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Domain;
using LIBERO.Api.Persistence;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Books;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Reservations;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;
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
    [InlineData("?page=-1", "Page")]
    [InlineData("?page=abc", "Page")]
    [InlineData("?pageSize=abc", "PageSize")]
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

    // ================= GET /api/books/{id} (#14, BE-202) =================

    [Fact]
    public async Task BE_202_GetBookById_WithoutToken_Returns401_AndAdmin_Returns403()
    {
        var existingId = await GetFirstActiveBookIdAsync();

        var unauth = await _factory.CreateClient().GetAsync($"/api/books/{existingId}");
        Assert.Equal(HttpStatusCode.Unauthorized, unauth.StatusCode);

        var adminRes = await _factory.CreateClient().AsRole(UserRole.Admin, _adminId).GetAsync($"/api/books/{existingId}");
        Assert.Equal(HttpStatusCode.Forbidden, adminRes.StatusCode);
    }

    [Fact]
    public async Task BE_202_FR_CAT_04_GetBookById_ReaderAndLibrarian_ReturnsFullBookDetailDtoWithPrimaryAuthorAndNullFlags()
    {
        long bookId;
        long primaryAuthorId;
        await using (var db = PostgresFixture.NewContext(_connectionString))
        {
            var primary = new Author { AuthorName = "Nguyễn Nhật Ánh" };
            var secondary = new Author { AuthorName = "Đồng tác giả" };
            db.Authors.AddRange(primary, secondary);
            await db.SaveChangesAsync();

            primaryAuthorId = primary.AuthorId;
            var book = new Book
            {
                Title = "Cho tôi xin một vé đi tuổi thơ",
                Isbn = "978-604-2-00099-9",
                CategoryId = _kinhTeCategory.CategoryId,
                Publisher = "NXB Trẻ",
                PublicationYear = 2018,
                Price = 85_000m,
                CallNumber = "895.92 NGU",
                ShelfLocation = "Tầng 2 · B4",
                Summary = "Truyện dài về tuổi thơ.",
                CoverImageUrl = "https://cdn.example.com/ve-di-tuoi-tho.png",
                TotalCopies = 5,
                AvailableCopies = 2,
                RatingAverage = 4.75m,
                IsActive = true,
                SearchText = TextNormalizer.BuildBookSearchText("Cho tôi xin một vé đi tuổi thơ", "978-604-2-00099-9", primary.AuthorName, "895.92 NGU")
            };
            book.BookAuthors.Add(new BookAuthor { AuthorId = secondary.AuthorId, AuthorOrder = 2 });
            book.BookAuthors.Add(new BookAuthor { AuthorId = primary.AuthorId, AuthorOrder = 1 });
            db.Books.Add(book);
            await db.SaveChangesAsync();
            bookId = book.BookId;
        }

        foreach (var (role, userId) in new[] { (UserRole.Reader, _readerId), (UserRole.Librarian, _librarianId) })
        {
            var response = await _factory.CreateClient().AsRole(role, userId).GetAsync($"/api/books/{bookId}");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var detail = await response.Content.ReadFromJsonAsync<BookDetailDto>(Web);
            Assert.NotNull(detail);
            Assert.Equal(IdConversion.ToContract(bookId), detail.BookId);
            Assert.Equal("Cho tôi xin một vé đi tuổi thơ", detail.Title);
            Assert.Equal("978-604-2-00099-9", detail.Isbn);
            Assert.Equal(IdConversion.ToContract(primaryAuthorId), detail.AuthorId);
            Assert.Equal("Nguyễn Nhật Ánh", detail.AuthorName);
            Assert.Equal(IdConversion.ToContract(_kinhTeCategory.CategoryId), detail.CategoryId);
            Assert.Equal(_kinhTeCategory.CategoryName, detail.CategoryName);
            Assert.Equal("NXB Trẻ", detail.Publisher);
            Assert.Equal((short)2018, detail.PublishYear);
            Assert.Equal(85_000m, detail.Price);
            Assert.Equal("895.92 NGU", detail.CallNumber);
            Assert.Equal("Tầng 2 · B4", detail.ShelfLocation);
            Assert.Equal("Truyện dài về tuổi thơ.", detail.Description);
            Assert.Equal("https://cdn.example.com/ve-di-tuoi-tho.png", detail.CoverImageUrl);
            Assert.Equal(5, detail.TotalCopies);
            Assert.Equal(2, detail.AvailableCopies);
            Assert.Equal(BookAvailabilityStatus.Limited, detail.AvailabilityStatus);
            Assert.Equal(4.75m, detail.RatingAverage);
            Assert.True(detail.IsActive);
            if (role == UserRole.Reader)
            {
                Assert.False(detail.IsWishlisted); // BE-207: Reader nhận IsWishlisted = true/false
                Assert.False(detail.CanReview);    // BE-208: Reader chưa mượn-trả → false
            }
            else
            {
                Assert.Null(detail.IsWishlisted);  // Librarian/Admin luôn nhận null
                Assert.Null(detail.CanReview);     // Librarian/Admin luôn nhận null
            }
        }
    }

    [Fact]
    public async Task BE_202_BR_21_GetBookById_InactiveBook_Returns404ForReader_AndReturnsDetailForLibrarian()
    {
        long inactiveId;
        await using (var db = PostgresFixture.NewContext(_connectionString))
        {
            inactiveId = await db.Books
                .Where(b => !b.IsActive)
                .Select(b => b.BookId)
                .FirstAsync();
        }

        var readerResponse = await _factory.CreateClient()
            .AsRole(UserRole.Reader, _readerId)
            .GetAsync($"/api/books/{inactiveId}");
        Assert.Equal(HttpStatusCode.NotFound, readerResponse.StatusCode);
        var readerError = await readerResponse.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.NotNull(readerError);
        Assert.Equal(404, readerError.Status);

        var librarianResponse = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .GetAsync($"/api/books/{inactiveId}");
        Assert.Equal(HttpStatusCode.OK, librarianResponse.StatusCode);
        var detail = await librarianResponse.Content.ReadFromJsonAsync<BookDetailDto>(Web);
        Assert.NotNull(detail);
        Assert.False(detail.IsActive);
        Assert.Equal("Sách Ngừng Lưu Hành", detail.Title);
    }

    [Theory]
    [InlineData("999999")]
    [InlineData("0")]
    [InlineData("-1")]
    public async Task BE_202_BR_43_GetBookById_NotFoundOrInvalidId_Returns404ApiError(string id)
    {
        var response = await _factory.CreateClient()
            .AsRole(UserRole.Reader, _readerId)
            .GetAsync($"/api/books/{id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.NotNull(error);
        Assert.Equal(404, error.Status);
        Assert.False(string.IsNullOrWhiteSpace(error.Message));
    }

    private async Task<long> GetFirstActiveBookIdAsync()
    {
        await using var db = PostgresFixture.NewContext(_connectionString);
        return await db.Books.Where(b => b.IsActive).Select(b => b.BookId).FirstAsync();
    }

    // ================= POST /api/books (#16, BE-203 phần 1) =================

    [Fact]
    public async Task BE_203_CreateBook_WithoutToken_Returns401_AndReaderOrAdmin_Returns403()
    {
        var request = NewCreateRequest("978-604-9-11111-1", "LB-000400");

        Assert.Equal(HttpStatusCode.Unauthorized,
            (await _factory.CreateClient().PostAsJsonAsync("/api/books", request, Web)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await _factory.CreateClient().AsRole(UserRole.Reader, _readerId).PostAsJsonAsync("/api/books", request, Web)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await _factory.CreateClient().AsRole(UserRole.Admin, _adminId).PostAsJsonAsync("/api/books", request, Web)).StatusCode);
    }

    [Fact]
    public async Task BE_203_FR_BOOK_02_BR_19_D_06_D_25_BR_36_CreateBook_ValidRequest_CreatesBookCopiesAndAuditLog()
    {
        var request = new CreateBookRequest
        {
            Title = "  Kiến trúc Phần mềm Thực chiến  ",
            Isbn = "978-604-9-22222-1",
            AuthorName = "  Phạm Văn Mới  ",
            CategoryName = "  Kiến trúc hệ thống  ",
            Publisher = "NXB Thông tin",
            PublishYear = 2025,
            Price = 185_000m,
            CallNumber = "005.12 PHA",
            ShelfLocation = "Tầng 3 · A2",
            Description = "Sách chuyên khảo.",
            CopyCount = 3,
            StartBarcode = "LB-000501",
            InitialCondition = CopyCondition.MinorDamage
        };

        var librarianClient = _factory.CreateClient().AsRole(UserRole.Librarian, _librarianId);
        var response = await librarianClient.PostAsJsonAsync("/api/books", request, Web);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<BookDetailDto>(Web);
        Assert.NotNull(created);
        Assert.True(created.BookId > 0);
        Assert.Equal("Kiến trúc Phần mềm Thực chiến", created.Title);
        Assert.Equal("978-604-9-22222-1", created.Isbn);
        Assert.Equal("Phạm Văn Mới", created.AuthorName);
        Assert.Equal("Kiến trúc hệ thống", created.CategoryName);
        Assert.Equal("NXB Thông tin", created.Publisher);
        Assert.Equal(2025, created.PublishYear);
        Assert.Equal(185_000m, created.Price);
        Assert.Equal("005.12 PHA", created.CallNumber);
        Assert.Equal("Tầng 3 · A2", created.ShelfLocation);
        Assert.Equal("Sách chuyên khảo.", created.Description);
        Assert.Equal(3, created.TotalCopies);
        Assert.Equal(3, created.AvailableCopies);
        Assert.Equal(BookAvailabilityStatus.Limited, created.AvailabilityStatus);
        Assert.True(created.IsActive);

        await using (var db = PostgresFixture.NewContext(_connectionString))
        {
            var copies = await db.BookCopies
                .Where(c => c.BookId == created.BookId)
                .OrderBy(c => c.Barcode)
                .ToListAsync();
            Assert.Equal(["LB-000501", "LB-000502", "LB-000503"], copies.Select(c => c.Barcode));
            Assert.All(copies, c =>
            {
                Assert.Equal(CopyStatus.Available, c.Status);
                Assert.Equal(CopyCondition.MinorDamage, c.ConditionStatus);
                Assert.Equal("Tầng 3", c.FloorLabel);
                Assert.Equal("A2", c.ShelfLabel);
            });

            var audit = await db.AuditLogs
                .Where(a => a.Action == AuditActions.BookCreated && a.EntityId == created.BookId.ToString())
                .SingleAsync();
            Assert.Equal("Book", audit.EntityType);
            Assert.Equal(_librarianId, audit.UserId);
            Assert.Contains("LB-000501 - LB-000503", audit.Details);
        }

        // Tìm được ngay qua BE-201 (không dấu) và đọc được qua BE-202
        var search = await librarianClient.GetFromJsonAsync<PagedResult<BookSummaryDto>>(
            "/api/books/search?query=" + Uri.EscapeDataString("kien truc phan mem thuc chien"), Web);
        Assert.NotNull(search);
        Assert.Contains(search.Items, b => b.BookId == created.BookId);
    }

    [Fact]
    public async Task BE_203_D_06_CreateBook_ReusesExistingCategoryAndAuthor_AccentAndCaseInsensitive()
    {
        int categoriesBefore;
        int authorsBefore;
        await using (var db = PostgresFixture.NewContext(_connectionString))
        {
            categoriesBefore = await db.Categories.CountAsync();
            authorsBefore = await db.Authors.CountAsync();
        }

        var request = NewCreateRequest("978-604-9-33333-1", "LB-000550",
            authorName: "do xuan loi",
            categoryName: "cong nghe thong tin");

        var response = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .PostAsJsonAsync("/api/books", request, Web);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<BookDetailDto>(Web);
        Assert.NotNull(created);
        Assert.Equal(IdConversion.ToContract(_cnttCategory.CategoryId), created.CategoryId);
        Assert.Equal("Công nghệ thông tin", created.CategoryName);
        Assert.Equal("Đỗ Xuân Lôi", created.AuthorName);

        await using (var db = PostgresFixture.NewContext(_connectionString))
        {
            Assert.Equal(categoriesBefore, await db.Categories.CountAsync());
            Assert.Equal(authorsBefore, await db.Authors.CountAsync());
        }
    }

    [Theory]
    [InlineData("978-604-0-00101-1")] // trùng chính xác
    [InlineData("9786040001011")]     // trùng sau khi bỏ dấu gạch
    public async Task BE_203_BR_20_CreateBook_DuplicateIsbn_Returns409DuplicateIsbn(string duplicateIsbn)
    {
        var request = NewCreateRequest(duplicateIsbn, "LB-000580");

        var response = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .PostAsJsonAsync("/api/books", request, Web);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.NotNull(error);
        Assert.Equal(ApiErrorCodes.DuplicateIsbn, error.Code);
    }

    [Fact]
    public async Task BE_203_BR_19_CreateBook_OverlappingBarcodeRange_Returns409AndCreatesNothing()
    {
        var librarianClient = _factory.CreateClient().AsRole(UserRole.Librarian, _librarianId);

        var first = NewCreateRequest("978-604-9-44444-1", "LB-000602", copyCount: 1);
        Assert.Equal(HttpStatusCode.Created, (await librarianClient.PostAsJsonAsync("/api/books", first, Web)).StatusCode);

        // Dãy LB-000601..LB-000603 đè lên LB-000602 đã có → từ chối toàn bộ, không tạo LB-000601
        var overlapping = NewCreateRequest("978-604-9-44444-2", "LB-000601", copyCount: 3);
        var response = await librarianClient.PostAsJsonAsync("/api/books", overlapping, Web);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.NotNull(error);
        Assert.Equal(ApiErrorCodes.DuplicateBarcode, error.Code);

        await using var db = PostgresFixture.NewContext(_connectionString);
        Assert.False(await db.Books.AnyAsync(b => b.Isbn == "978-604-9-44444-2"));
        Assert.False(await db.BookCopies.AnyAsync(c => c.Barcode == "LB-000601"));
    }

    // ---------- SYS-DF05: định dạng ISBN và năm xuất bản ----------

    [Theory]
    [InlineData("ABC-123")]
    [InlineData("12345")]
    [InlineData("978-604-9-4444")]
    [InlineData("97860494444X3")]
    public async Task BE_203_BR_20_BR_45_CreateBook_MalformedIsbn_Returns400(string isbn)
    {
        var response = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .PostAsJsonAsync("/api/books", NewCreateRequest(isbn, "LB-700100"), Web);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.Contains("Isbn", error!.FieldErrors!.Keys);
    }

    [Theory]
    [InlineData("0-306-40615-2", "LB-700200")] // ISBN-10
    [InlineData("080442957X", "LB-700300")]    // ISBN-10 kết thúc bằng X
    public async Task BE_203_BR_20_CreateBook_Isbn10_IsAccepted(string isbn, string barcode)
    {
        var response = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .PostAsJsonAsync("/api/books", NewCreateRequest(isbn, barcode), Web);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Theory]
    [InlineData(1, HttpStatusCode.Created, "978-604-9-70001-1", "LB-700400")]
    [InlineData(2, HttpStatusCode.BadRequest, "978-604-9-70002-8", "LB-700500")]
    public async Task BE_203_BR_45_CreateBook_PublishYear_UpToNextYearOnly(
        int yearsAhead, HttpStatusCode expected, string isbn, string barcode)
    {
        var request = NewCreateRequest(isbn, barcode, publishYear: DateTime.UtcNow.AddHours(7).Year + yearsAhead);

        var response = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .PostAsJsonAsync("/api/books", request, Web);

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task BE_203_BR_45_D_25_CreateBook_InvalidInput_Returns400WithFieldErrors()
    {
        // Tầng DataAnnotations (ModelStateErrorFactory): giá âm, chuỗi rỗng và số bản sao < 1.
        var modelInvalid = new CreateBookRequest
        {
            Title = "Valid Title",
            Isbn = "978-604-9-44444-3",
            AuthorName = "",
            CategoryName = "Văn học",
            Price = -10m,
            CopyCount = 0,
            StartBarcode = "LB-000610"
        };

        var modelResponse = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .PostAsJsonAsync("/api/books", modelInvalid, Web);

        Assert.Equal(HttpStatusCode.BadRequest, modelResponse.StatusCode);
        var modelError = await modelResponse.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.NotNull(modelError?.FieldErrors);
        Assert.Equal(ApiErrorCodes.ValidationFailed, modelError.Code);
        foreach (var field in new[] { "AuthorName", "Price", "CopyCount" })
            Assert.True(modelError.FieldErrors.ContainsKey(field), $"Thiếu FieldErrors.{field}");

        // Tầng nghiệp vụ CatalogService: toàn khoảng trắng, ISBN không chứa chữ số, năm ngoài [1000..2200], barcode không chứa chữ số, InitialCondition không hợp lệ.
        var invalid = new CreateBookRequest
        {
            Title = "   ",
            Isbn = "---",
            AuthorName = "   ",
            CategoryName = " ",
            PublishYear = 999,
            Price = 10_000m,
            CopyCount = 1,
            StartBarcode = "LB-NODIGITS",
            InitialCondition = CopyCondition.Damaged
        };

        var response = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .PostAsJsonAsync("/api/books", invalid, Web);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.NotNull(error?.FieldErrors);
        Assert.Equal(ApiErrorCodes.ValidationFailed, error.Code);
        foreach (var field in new[] { "Title", "Isbn", "AuthorName", "CategoryName", "PublishYear", "StartBarcode", "InitialCondition" })
            Assert.True(error.FieldErrors.ContainsKey(field), $"Thiếu FieldErrors.{field}");
    }

    [Theory]
    [InlineData(BarcodeSequence.MaxCount + 1)]
    [InlineData(int.MaxValue)]
    public async Task BE_203_BR_19_D_36_CreateBook_CopyCountAboveMax_Returns400WithFieldErrors_AndCreatesNothing(int copyCount)
    {
        var request = NewCreateRequest("978-604-9-77777-1", "B0000000001", copyCount);

        var response = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .PostAsJsonAsync("/api/books", request, Web);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.Equal(ApiErrorCodes.ValidationFailed, error?.Code);
        Assert.NotNull(error?.FieldErrors);
        Assert.True(error.FieldErrors.ContainsKey("CopyCount"), "Thiếu FieldErrors.CopyCount");

        await using var db = PostgresFixture.NewContext(_connectionString);
        Assert.False(await db.Books.AnyAsync(b => b.Title == request.Title));
        Assert.False(await db.BookCopies.AnyAsync(c => c.Barcode.StartsWith("B00000000")));
    }

    [Fact]
    public async Task BE_203_BR_19_D_36_CreateBook_CopyCountExactlyMax_Succeeds()
    {
        var request = NewCreateRequest("978-604-9-77777-2", "MAX0000001", BarcodeSequence.MaxCount);

        var response = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .PostAsJsonAsync("/api/books", request, Web);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var book = await response.Content.ReadFromJsonAsync<BookDetailDto>(Web);
        Assert.Equal(BarcodeSequence.MaxCount, book?.TotalCopies);
    }

    [Fact]
    public async Task BE_203_BR_38_CreateBook_ConcurrentSameIsbn_OnlyOneSucceeds()
    {
        var req1 = NewCreateRequest("978-604-9-55555-1", "LB-000701");
        var req2 = NewCreateRequest("978-604-9-55555-1", "LB-000711");

        var responses = await Concurrent.SendTogetherAsync(
            () => _factory.CreateClient().AsRole(UserRole.Librarian, _librarianId).PostAsJsonAsync("/api/books", req1, Web),
            () => _factory.CreateClient().AsRole(UserRole.Librarian, _librarianId).PostAsJsonAsync("/api/books", req2, Web));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task BE_203_BR_19_BR_38_CreateBook_ConcurrentOverlappingBarcode_OnlyOneSucceeds()
    {
        var req1 = NewCreateRequest("978-604-9-66666-1", "LB-000801", copyCount: 2);
        var req2 = NewCreateRequest("978-604-9-66666-2", "LB-000802", copyCount: 2);

        var responses = await Concurrent.SendTogetherAsync(
            () => _factory.CreateClient().AsRole(UserRole.Librarian, _librarianId).PostAsJsonAsync("/api/books", req1, Web),
            () => _factory.CreateClient().AsRole(UserRole.Librarian, _librarianId).PostAsJsonAsync("/api/books", req2, Web));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task BE_203_UpdateBook_WithoutToken_Returns401_AndReaderOrAdmin_Returns403()
    {
        var activeBookId = IdConversion.ToContract(await GetFirstActiveBookIdAsync());
        var req = NewUpdateRequest();

        var unauth = await _factory.CreateClient().PutAsJsonAsync($"/api/books/{activeBookId}", req, Web);
        Assert.Equal(HttpStatusCode.Unauthorized, unauth.StatusCode);

        var readerResp = await _factory.CreateClient()
            .AsRole(UserRole.Reader, _readerId)
            .PutAsJsonAsync($"/api/books/{activeBookId}", req, Web);
        Assert.Equal(HttpStatusCode.Forbidden, readerResp.StatusCode);

        var adminResp = await _factory.CreateClient()
            .AsRole(UserRole.Admin, _adminId)
            .PutAsJsonAsync($"/api/books/{activeBookId}", req, Web);
        Assert.Equal(HttpStatusCode.Forbidden, adminResp.StatusCode);
    }

    [Theory]
    [InlineData("999999")]
    [InlineData("0")]
    [InlineData("-1")]
    public async Task BE_203_BR_43_UpdateBook_NotFoundOrInvalidId_Returns404ApiError(string id)
    {
        var response = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .PutAsJsonAsync($"/api/books/{id}", NewUpdateRequest(), Web);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.NotNull(error);
        Assert.Equal(404, error.Status);
        Assert.False(string.IsNullOrWhiteSpace(error.Message));
    }

    [Fact]
    public async Task BE_203_FR_BOOK_03_D_06_BR_36_UpdateBook_MetadataAndAuthorCategory_UpdatesSearchTextAndAuditLog()
    {
        var createResp = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .PostAsJsonAsync("/api/books", NewCreateRequest("978-604-9-88881-1", "LB-000851", copyCount: 1), Web);
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var created = (await createResp.Content.ReadFromJsonAsync<BookDetailDto>(Web))!;

        var updateReq = new UpdateBookRequest
        {
            Title = "Thiết kế Hệ thống Phân tán Mới",
            AuthorName = "Tác giả Đã Đổi Tên",
            CategoryName = "  cong nghe thong tin ",
            Publisher = "NXB Mới",
            PublishYear = 2025,
            Price = 185_000m,
            CallNumber = "QA76.99",
            ShelfLocation = "Tầng 4 · Kệ D1",
            Description = "Mô tả đã cập nhật",
            IsActive = true,
            AdditionalCopies = 0
        };

        var updateResp = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .PutAsJsonAsync($"/api/books/{created.BookId}", updateReq, Web);

        Assert.Equal(HttpStatusCode.OK, updateResp.StatusCode);
        var updated = await updateResp.Content.ReadFromJsonAsync<BookDetailDto>(Web);
        Assert.NotNull(updated);
        Assert.Equal(created.BookId, updated.BookId);
        Assert.Equal(created.Isbn, updated.Isbn);
        Assert.Equal(created.CategoryId, updated.CategoryId);
        Assert.NotEqual(created.AuthorId, updated.AuthorId);
        Assert.Equal("Tác giả Đã Đổi Tên", updated.AuthorName);
        Assert.Equal("Công nghệ thông tin", updated.CategoryName);
        Assert.Equal("NXB Mới", updated.Publisher);
        Assert.Equal(2025, updated.PublishYear);
        Assert.Equal(185_000m, updated.Price);
        Assert.Equal("QA76.99", updated.CallNumber);
        Assert.Equal("Tầng 4 · Kệ D1", updated.ShelfLocation);
        Assert.Equal("Mô tả đã cập nhật", updated.Description);
        Assert.Equal(1, updated.TotalCopies);
        Assert.Equal(1, updated.AvailableCopies);

        // SearchText đã được cập nhật cho tên/tác giả/mã phân loại mới và không còn khớp tiêu đề cũ.
        var searchNew = await _factory.CreateClient()
            .AsRole(UserRole.Reader, _readerId)
            .GetFromJsonAsync<PagedResult<BookSummaryDto>>("/api/books/search?query=he%20thong%20phan%20tan%20moi", Web);
        Assert.Contains(searchNew!.Items, b => b.BookId == created.BookId);

        var searchNewAuthor = await _factory.CreateClient()
            .AsRole(UserRole.Reader, _readerId)
            .GetFromJsonAsync<PagedResult<BookSummaryDto>>("/api/books/search?query=da%20doi%20ten", Web);
        Assert.Contains(searchNewAuthor!.Items, b => b.BookId == created.BookId);

        var searchOld = await _factory.CreateClient()
            .AsRole(UserRole.Reader, _readerId)
            .GetFromJsonAsync<PagedResult<BookSummaryDto>>("/api/books/search?query=9786049888811", Web);
        Assert.Contains(searchOld!.Items, b => b.BookId == created.BookId);

        await using var db = PostgresFixture.NewContext(_connectionString);
        var dbBookId = IdConversion.ToDb(created.BookId);
        var authors = await db.BookAuthors.Where(ba => ba.BookId == dbBookId).ToListAsync();
        Assert.Single(authors);
        Assert.Equal(1, authors[0].AuthorOrder);

        var auditRows = await db.AuditLogs
            .Where(a => a.EntityType == "Book" && a.EntityId == created.BookId.ToString())
            .OrderBy(a => a.AuditLogId)
            .ToListAsync();
        Assert.Contains(auditRows, a => a.Action == AuditActions.BookUpdated);
        Assert.DoesNotContain(auditRows, a => a.Action == AuditActions.StockAdded);
    }

    [Fact]
    public async Task BE_203_BR_21_UpdateBook_DisableAndReactivate_HidesFromReaderOnlyWhenInactive()
    {
        var createResp = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .PostAsJsonAsync("/api/books", NewCreateRequest("978-604-9-88882-1", "LB-000861", copyCount: 1), Web);
        var created = (await createResp.Content.ReadFromJsonAsync<BookDetailDto>(Web))!;

        var disableReq = new UpdateBookRequest
        {
            Title = created.Title,
            AuthorName = created.AuthorName,
            CategoryName = created.CategoryName,
            Price = created.Price,
            IsActive = false
        };

        var disableResp = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .PutAsJsonAsync($"/api/books/{created.BookId}", disableReq, Web);
        Assert.Equal(HttpStatusCode.OK, disableResp.StatusCode);
        Assert.False((await disableResp.Content.ReadFromJsonAsync<BookDetailDto>(Web))!.IsActive);

        var readerGet = await _factory.CreateClient()
            .AsRole(UserRole.Reader, _readerId)
            .GetAsync($"/api/books/{created.BookId}");
        Assert.Equal(HttpStatusCode.NotFound, readerGet.StatusCode);

        var libGet = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .GetAsync($"/api/books/{created.BookId}");
        Assert.Equal(HttpStatusCode.OK, libGet.StatusCode);

        var reactivateReq = new UpdateBookRequest
        {
            Title = created.Title,
            AuthorName = created.AuthorName,
            CategoryName = created.CategoryName,
            Price = created.Price,
            IsActive = true
        };
        var reactivateResp = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .PutAsJsonAsync($"/api/books/{created.BookId}", reactivateReq, Web);
        Assert.Equal(HttpStatusCode.OK, reactivateResp.StatusCode);

        var readerAfter = await _factory.CreateClient()
            .AsRole(UserRole.Reader, _readerId)
            .GetAsync($"/api/books/{created.BookId}");
        Assert.Equal(HttpStatusCode.OK, readerAfter.StatusCode);
    }

    [Fact]
    public async Task BE_203_FR_BOOK_03_BR_19_D_25_BR_36_UpdateBook_AddCopies_GeneratesBarcodesAndLogsStockAdded()
    {
        var createResp = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .PostAsJsonAsync("/api/books", NewCreateRequest("978-604-9-88883-1", "LB-000871", copyCount: 2), Web);
        var created = (await createResp.Content.ReadFromJsonAsync<BookDetailDto>(Web))!;

        var addCopiesReq = new UpdateBookRequest
        {
            Title = created.Title,
            AuthorName = created.AuthorName,
            CategoryName = created.CategoryName,
            Price = created.Price,
            ShelfLocation = "Tầng 3 · Kệ B2",
            IsActive = true,
            AdditionalCopies = 3,
            StartBarcode = "LB-000901",
            InitialCondition = CopyCondition.MinorDamage
        };

        var updateResp = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .PutAsJsonAsync($"/api/books/{created.BookId}", addCopiesReq, Web);

        Assert.Equal(HttpStatusCode.OK, updateResp.StatusCode);
        var updated = await updateResp.Content.ReadFromJsonAsync<BookDetailDto>(Web);
        Assert.Equal(5, updated?.TotalCopies);
        Assert.Equal(5, updated?.AvailableCopies);

        await using var db = PostgresFixture.NewContext(_connectionString);
        var dbBookId = IdConversion.ToDb(created.BookId);
        var addedCopies = await db.BookCopies
            .Where(c => c.BookId == dbBookId && new[] { "LB-000901", "LB-000902", "LB-000903" }.Contains(c.Barcode))
            .OrderBy(c => c.Barcode)
            .ToListAsync();
        Assert.Equal(3, addedCopies.Count);
        Assert.All(addedCopies, c =>
        {
            Assert.Equal(CopyCondition.MinorDamage, c.ConditionStatus);
            Assert.Equal(CopyStatus.Available, c.Status);
            Assert.Equal("Tầng 3", c.FloorLabel);
            Assert.Equal("Kệ B2", c.ShelfLabel);
        });

        var auditRows = await db.AuditLogs
            .Where(a => a.EntityType == "Book" && a.EntityId == created.BookId.ToString())
            .ToListAsync();
        Assert.Contains(auditRows, a => a.Action == AuditActions.StockAdded);
    }

    [Fact]
    public async Task BE_203_BR_19_UpdateBook_OverlappingBarcode_Returns409AndRollsBackEverything()
    {
        await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .PostAsJsonAsync("/api/books", NewCreateRequest("978-604-9-88884-1", "LB-000911", copyCount: 1), Web);

        var targetResp = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .PostAsJsonAsync("/api/books", NewCreateRequest("978-604-9-88884-2", "LB-000915", copyCount: 1), Web);
        var target = (await targetResp.Content.ReadFromJsonAsync<BookDetailDto>(Web))!;

        var req = new UpdateBookRequest
        {
            Title = "Tiêu đề phải bị rollback",
            AuthorName = target.AuthorName,
            CategoryName = target.CategoryName,
            Price = 999_000m,
            IsActive = false,
            AdditionalCopies = 2,
            StartBarcode = "LB-000910"
        };

        var conflict = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .PutAsJsonAsync($"/api/books/{target.BookId}", req, Web);

        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        var error = await conflict.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.Equal(ApiErrorCodes.DuplicateBarcode, error?.Code);

        await using var db = PostgresFixture.NewContext(_connectionString);
        var dbBook = await db.Books.SingleAsync(b => b.BookId == IdConversion.ToDb(target.BookId));
        Assert.Equal(target.Title, dbBook.Title);
        Assert.True(dbBook.IsActive);
        Assert.Equal(1, dbBook.TotalCopies);
        Assert.False(await db.BookCopies.AnyAsync(c => c.Barcode == "LB-000910"));
    }

    [Fact]
    public async Task BE_203_BR_45_D_36_UpdateBook_InvalidInput_Returns400WithFieldErrors()
    {
        var activeBookId = IdConversion.ToContract(await GetFirstActiveBookIdAsync());
        var modelInvalid = new UpdateBookRequest
        {
            Title = "Hợp lệ",
            AuthorName = "",
            CategoryName = "Văn học",
            Price = -10m,
            IsActive = true,
            AdditionalCopies = -1
        };

        var modelResponse = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .PutAsJsonAsync($"/api/books/{activeBookId}", modelInvalid, Web);

        Assert.Equal(HttpStatusCode.BadRequest, modelResponse.StatusCode);
        var modelError = await modelResponse.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.Equal(ApiErrorCodes.ValidationFailed, modelError?.Code);
        Assert.NotNull(modelError?.FieldErrors);
        foreach (var field in new[] { "AuthorName", "Price", "AdditionalCopies" })
            Assert.True(modelError.FieldErrors.ContainsKey(field), $"Thiếu FieldErrors.{field}");

        var serviceInvalid = new UpdateBookRequest
        {
            Title = "   ",
            AuthorName = "   ",
            CategoryName = " ",
            PublishYear = 999,
            Price = 10_000m,
            IsActive = true,
            AdditionalCopies = 2,
            StartBarcode = "LB-NODIGITS",
            InitialCondition = CopyCondition.Damaged
        };

        var serviceResponse = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .PutAsJsonAsync($"/api/books/{activeBookId}", serviceInvalid, Web);

        Assert.Equal(HttpStatusCode.BadRequest, serviceResponse.StatusCode);
        var serviceError = await serviceResponse.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.Equal(ApiErrorCodes.ValidationFailed, serviceError?.Code);
        Assert.NotNull(serviceError?.FieldErrors);
        foreach (var field in new[] { "Title", "AuthorName", "CategoryName", "PublishYear", "StartBarcode", "InitialCondition" })
            Assert.True(serviceError.FieldErrors.ContainsKey(field), $"Thiếu FieldErrors.{field}");

        var overMax = NewUpdateRequest(additionalCopies: BarcodeSequence.MaxCount + 1, startBarcode: "U000000001");
        var overMaxResponse = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .PutAsJsonAsync($"/api/books/{activeBookId}", overMax, Web);

        Assert.Equal(HttpStatusCode.BadRequest, overMaxResponse.StatusCode);
        var overMaxError = await overMaxResponse.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.True(overMaxError?.FieldErrors?.ContainsKey("AdditionalCopies"), "Thiếu FieldErrors.AdditionalCopies");
    }

    [Theory]
    [InlineData(CopyCondition.Damaged)]
    [InlineData(CopyCondition.Lost)]
    public async Task BE_203_BR_45_UpdateBook_NoCopiesAdded_IgnoresInitialCondition(CopyCondition unusedCondition)
    {
        var created = await CreateBookForUpdateAsync("978-604-9-88883-1", "LB-000871");
        var request = new UpdateBookRequest
        {
            Title = "Chỉ đổi tiêu đề",
            AuthorName = created.AuthorName,
            CategoryName = created.CategoryName,
            Price = created.Price,
            IsActive = true,
            AdditionalCopies = 0,
            InitialCondition = unusedCondition // không dùng khi không thêm bản sao
        };

        var response = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .PutAsJsonAsync($"/api/books/{created.BookId}", request, Web);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Chỉ đổi tiêu đề", (await response.Content.ReadFromJsonAsync<BookDetailDto>(Web))!.Title);
    }

    [Fact]
    public async Task BE_203_BR_36_UpdateBook_NothingChangedAndNoCopies_WritesNoAudit()
    {
        var created = await CreateBookForUpdateAsync("978-604-9-88883-2", "LB-000872");
        var request = new UpdateBookRequest
        {
            Title = created.Title,
            AuthorName = created.AuthorName,
            CategoryName = created.CategoryName,
            Publisher = created.Publisher,
            PublishYear = created.PublishYear,
            Price = created.Price,
            CallNumber = created.CallNumber,
            ShelfLocation = created.ShelfLocation,
            Description = created.Description,
            IsActive = created.IsActive
        };

        var response = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .PutAsJsonAsync($"/api/books/{created.BookId}", request, Web);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var db = PostgresFixture.NewContext(_connectionString);
        var entityId = created.BookId.ToString();
        Assert.Equal(0, await db.AuditLogs.CountAsync(a => a.EntityType == "Book" && a.EntityId == entityId && a.Action == AuditActions.BookUpdated));
    }

    [Fact]
    public async Task BE_203_BR_45_UpdateBook_OversizedCountWithoutStartBarcode_ReportsOnlyAdditionalCopies()
    {
        var created = await CreateBookForUpdateAsync("978-604-9-88883-3", "LB-000873");

        var response = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .PutAsJsonAsync($"/api/books/{created.BookId}", NewUpdateRequest(additionalCopies: BarcodeSequence.MaxCount + 1), Web);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.Equal(["AdditionalCopies"], error!.FieldErrors!.Keys.ToArray());
    }

    private async Task<BookDetailDto> CreateBookForUpdateAsync(string isbn, string startBarcode)
    {
        var response = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .PostAsJsonAsync("/api/books", NewCreateRequest(isbn, startBarcode, copyCount: 1), Web);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<BookDetailDto>(Web))!;
    }

    [Fact]
    public async Task BE_203_BR_19_BR_38_UpdateBook_ConcurrentAddCopies_SerializesAndPreventsLostUpdate()
    {
        var createResp = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .PostAsJsonAsync("/api/books", NewCreateRequest("978-604-9-88885-1", "LB-000920", copyCount: 1), Web);
        var created = (await createResp.Content.ReadFromJsonAsync<BookDetailDto>(Web))!;

        var reqOverlap1 = NewUpdateRequest(additionalCopies: 2, startBarcode: "LB-000921");
        var reqOverlap2 = NewUpdateRequest(additionalCopies: 2, startBarcode: "LB-000922");

        var overlapResponses = await Concurrent.SendTogetherAsync(
            () => _factory.CreateClient().AsRole(UserRole.Librarian, _librarianId).PutAsJsonAsync($"/api/books/{created.BookId}", reqOverlap1, Web),
            () => _factory.CreateClient().AsRole(UserRole.Librarian, _librarianId).PutAsJsonAsync($"/api/books/{created.BookId}", reqOverlap2, Web));

        Assert.Single(overlapResponses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(overlapResponses, r => r.StatusCode == HttpStatusCode.Conflict);

        var reqDisjoint1 = NewUpdateRequest(additionalCopies: 2, startBarcode: "LB-000931");
        var reqDisjoint2 = NewUpdateRequest(additionalCopies: 2, startBarcode: "LB-000941");

        var disjointResponses = await Concurrent.SendTogetherAsync(
            () => _factory.CreateClient().AsRole(UserRole.Librarian, _librarianId).PutAsJsonAsync($"/api/books/{created.BookId}", reqDisjoint1, Web),
            () => _factory.CreateClient().AsRole(UserRole.Librarian, _librarianId).PutAsJsonAsync($"/api/books/{created.BookId}", reqDisjoint2, Web));

        Assert.All(disjointResponses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));

        await using var db = PostgresFixture.NewContext(_connectionString);
        var dbBook = await db.Books.SingleAsync(b => b.BookId == IdConversion.ToDb(created.BookId));
        Assert.Equal(7, dbBook.TotalCopies);
        Assert.Equal(7, dbBook.AvailableCopies);
    }

    // ================= GET /api/books/lookup (#15, BE-204) =================

    [Fact]
    public async Task BE_204_Lookup_WithoutToken_Returns401_AndReaderOrAdmin_Returns403()
    {
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await _factory.CreateClient().GetAsync("/api/books/lookup?isbn=978-604-0-00101-1")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await _factory.CreateClient().AsRole(UserRole.Reader, _readerId).GetAsync("/api/books/lookup?isbn=978-604-0-00101-1")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await _factory.CreateClient().AsRole(UserRole.Admin, _adminId).GetAsync("/api/books/lookup?isbn=978-604-0-00101-1")).StatusCode);
    }

    [Fact]
    public async Task BE_204_BR_20_LookupByIsbn_ReturnsBookDetailWithNullCopy_EvenWhenInactive()
    {
        var active = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .GetFromJsonAsync<BookLookupResultDto>("/api/books/lookup?isbn=9786040001011", Web);
        Assert.NotNull(active);
        Assert.Equal("Giải thuật và Lập trình", active.Book.Title);
        Assert.Equal("978-604-0-00101-1", active.Book.Isbn);
        Assert.Null(active.Copy);

        var inactive = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .GetFromJsonAsync<BookLookupResultDto>("/api/books/lookup?isbn=978-0-00-000001-0", Web);
        Assert.NotNull(inactive);
        Assert.False(inactive.Book.IsActive);
        Assert.Null(inactive.Copy);

        var notFound = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .GetAsync("/api/books/lookup?isbn=978-0-00-000000-0");
        Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);
    }

    [Fact]
    public async Task BE_204_D_05_LookupByBarcode_ReturnsBookAndCopy_CaseInsensitive_And404WhenMissing()
    {
        var createResp = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .PostAsJsonAsync("/api/books", NewCreateRequest("978-604-9-12345-6", "LB-001001", copyCount: 2), Web);
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);

        var result = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .GetFromJsonAsync<BookLookupResultDto>("/api/books/lookup?barcode=lb-001002", Web);

        Assert.NotNull(result);
        Assert.Equal("978-604-9-12345-6", result.Book.Isbn);
        Assert.NotNull(result.Copy);
        Assert.Equal(result.Book.BookId, result.Copy.BookId);
        Assert.Equal("LB-001002", result.Copy.Barcode);
        Assert.Equal(CopyStatus.Available, result.Copy.Status);

        var missing = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .GetAsync("/api/books/lookup?barcode=LB-NOT-EXIST");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task BE_204_D_03_D_05_BR_13_LookupForCheckout_PrioritizesConfirmedReservationForUserCode_ThenLowestAvailableCopyId()
    {
        long bookId;
        string isbn = "978-604-9-22222-1";
        string readerACode;
        string readerBCode;
        int reservedCopyId;
        int firstAvailableCopyId;

        await using (var db = PostgresFixture.NewContext(_connectionString))
        {
            var readerA = Seed.NewUser(UserRole.Reader);
            var readerB = Seed.NewUser(UserRole.Reader);
            db.Users.AddRange(readerA, readerB);
            await db.SaveChangesAsync();
            readerACode = readerA.UserCode;
            readerBCode = readerB.UserCode;

            var author = new Author { AuthorName = "Tác giả Lookup" };
            var book = new Book
            {
                Title = "Sách ưu tiên đặt giữ",
                Isbn = isbn,
                CategoryId = _cnttCategory.CategoryId,
                Price = 95_000m,
                TotalCopies = 5,
                AvailableCopies = 2,
                IsActive = true,
                SearchText = TextNormalizer.BuildBookSearchText("Sách ưu tiên đặt giữ", isbn, author.AuthorName, null)
            };
            book.BookAuthors.Add(new BookAuthor { Author = author, AuthorOrder = 1 });

            var damagedCopy = new BookCopy { Barcode = "LB-001101", ConditionStatus = CopyCondition.Damaged, Status = CopyStatus.Withdrawn };
            var borrowedCopy = new BookCopy { Barcode = "LB-001102", ConditionStatus = CopyCondition.Good, Status = CopyStatus.Borrowed };
            var availableFirst = new BookCopy { Barcode = "LB-001103", ConditionStatus = CopyCondition.MinorDamage, Status = CopyStatus.Available };
            var availableSecond = new BookCopy { Barcode = "LB-001104", ConditionStatus = CopyCondition.Good, Status = CopyStatus.Available };
            var reservedForA = new BookCopy { Barcode = "LB-001105", ConditionStatus = CopyCondition.Good, Status = CopyStatus.Reserved };
            book.Copies.AddRange(damagedCopy, borrowedCopy, availableFirst, availableSecond, reservedForA);

            db.Books.Add(book);
            await db.SaveChangesAsync();

            var now = DateTimeOffset.UtcNow;
            db.Reservations.Add(new Reservation
            {
                UserId = readerA.UserId,
                BookId = book.BookId,
                BookCopyId = reservedForA.BookCopyId,
                ReservedAt = now.AddHours(-2),
                ExpirationDate = now.AddHours(24),
                Status = ReservationStatus.Confirmed,
                ConfirmedBy = IdConversion.ToDb(_librarianId),
                ConfirmedAt = now.AddHours(-1)
            });
            await db.SaveChangesAsync();

            bookId = book.BookId;
            firstAvailableCopyId = IdConversion.ToContract(availableFirst.BookCopyId);
            reservedCopyId = IdConversion.ToContract(reservedForA.BookCopyId);
        }

        // Reader A có đơn Confirmed còn hạn -> ưu tiên đúng bản đang giữ cho Reader A (không phân biệt hoa thường UserCode).
        var forA = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .GetFromJsonAsync<BookLookupResultDto>(
                $"/api/books/lookup?isbn={isbn}&forCheckout=true&userCode={Uri.EscapeDataString(readerACode.ToLowerInvariant())}", Web);
        Assert.NotNull(forA?.Copy);
        Assert.Equal(reservedCopyId, forA.Copy.BookCopyId);
        Assert.Equal("LB-001105", forA.Copy.Barcode);
        Assert.Equal(CopyStatus.Reserved, forA.Copy.Status);

        // Reader B không có đơn Confirmed -> chọn bản Available có BookCopyId nhỏ nhất.
        var forB = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .GetFromJsonAsync<BookLookupResultDto>(
                $"/api/books/lookup?isbn={isbn}&forCheckout=true&userCode={Uri.EscapeDataString(readerBCode)}", Web);
        Assert.NotNull(forB?.Copy);
        Assert.Equal(firstAvailableCopyId, forB.Copy.BookCopyId);
        Assert.Equal("LB-001103", forB.Copy.Barcode);
        Assert.Equal(CopyStatus.Available, forB.Copy.Status);

        // Không truyền UserCode -> chọn bản Available nhỏ nhất.
        var withoutReader = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .GetFromJsonAsync<BookLookupResultDto>($"/api/books/lookup?isbn={isbn}&forCheckout=true", Web);
        Assert.Equal(firstAvailableCopyId, withoutReader?.Copy?.BookCopyId);
        Assert.Equal(IdConversion.ToContract(bookId), withoutReader?.Book.BookId);
    }

    [Fact]
    public async Task BE_204_D_05_LookupForCheckout_UnavailableOrInactiveOrExpiredReservation_Returns409BookUnavailable()
    {
        const string reservedOnlyIsbn = "978-604-9-33333-1";
        string holderCode;
        string otherCode;

        await using (var db = PostgresFixture.NewContext(_connectionString))
        {
            var holder = Seed.NewUser(UserRole.Reader);
            var other = Seed.NewUser(UserRole.Reader);
            db.Users.AddRange(holder, other);
            await db.SaveChangesAsync();
            holderCode = holder.UserCode;
            otherCode = other.UserCode;

            // 1. Sách chỉ còn 1 bản Reserved cho holder -> holder vẫn mượn được nếu còn hạn, còn other -> 409.
            var author = new Author { AuthorName = "Tác giả Hết sách" };
            var reservedOnlyBook = new Book
            {
                Title = "Sách giữ hết",
                Isbn = reservedOnlyIsbn,
                CategoryId = _cnttCategory.CategoryId,
                Price = 80_000m,
                TotalCopies = 1,
                AvailableCopies = 0,
                IsActive = true,
                SearchText = TextNormalizer.BuildBookSearchText("Sách giữ hết", reservedOnlyIsbn, author.AuthorName, null)
            };
            reservedOnlyBook.BookAuthors.Add(new BookAuthor { Author = author, AuthorOrder = 1 });
            var copy = new BookCopy { Barcode = "LB-001201", ConditionStatus = CopyCondition.Good, Status = CopyStatus.Reserved };
            reservedOnlyBook.Copies.Add(copy);
            db.Books.Add(reservedOnlyBook);
            await db.SaveChangesAsync();

            var now = DateTimeOffset.UtcNow;
            db.Reservations.Add(new Reservation
            {
                UserId = holder.UserId,
                BookId = reservedOnlyBook.BookId,
                BookCopyId = copy.BookCopyId,
                ReservedAt = now.AddHours(-26),
                ExpirationDate = now.AddHours(-1), // Đã hết hạn xác nhận
                Status = ReservationStatus.Confirmed,
                ConfirmedBy = IdConversion.ToDb(_librarianId),
                ConfirmedAt = now.AddHours(-25)
            });

            // 2. Đầu sách vô hiệu hóa dù còn bản Available.
            var disabledBook = new Book
            {
                Title = "Sách ngừng lưu thông",
                Isbn = "978-604-9-33333-2",
                CategoryId = _cnttCategory.CategoryId,
                Price = 80_000m,
                TotalCopies = 1,
                AvailableCopies = 1,
                IsActive = false,
                SearchText = TextNormalizer.BuildBookSearchText("Sách ngừng lưu thông", "978-604-9-33333-2", author.AuthorName, null)
            };
            disabledBook.BookAuthors.Add(new BookAuthor { Author = author, AuthorOrder = 1 });
            disabledBook.Copies.Add(new BookCopy { Barcode = "LB-001202", ConditionStatus = CopyCondition.Good, Status = CopyStatus.Available });
            db.Books.Add(disabledBook);

            await db.SaveChangesAsync();
        }

        // Người khác -> 409 BOOK_UNAVAILABLE
        var forOther = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .GetAsync($"/api/books/lookup?isbn={reservedOnlyIsbn}&forCheckout=true&userCode={Uri.EscapeDataString(otherCode)}");
        Assert.Equal(HttpStatusCode.Conflict, forOther.StatusCode);
        Assert.Equal(ApiErrorCodes.BookUnavailable, (await forOther.Content.ReadFromJsonAsync<ApiError>(Web))?.Code);

        // Đơn Confirmed đã quá ExpirationDate -> cũng 409 BOOK_UNAVAILABLE
        var forExpiredHolder = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .GetAsync($"/api/books/lookup?isbn={reservedOnlyIsbn}&forCheckout=true&userCode={Uri.EscapeDataString(holderCode)}");
        Assert.Equal(HttpStatusCode.Conflict, forExpiredHolder.StatusCode);
        Assert.Equal(ApiErrorCodes.BookUnavailable, (await forExpiredHolder.Content.ReadFromJsonAsync<ApiError>(Web))?.Code);

        // Đầu sách IsActive = false với ForCheckout=true -> 409 BOOK_UNAVAILABLE
        var forInactive = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .GetAsync("/api/books/lookup?isbn=978-604-9-33333-2&forCheckout=true");
        Assert.Equal(HttpStatusCode.Conflict, forInactive.StatusCode);
        Assert.Equal(ApiErrorCodes.BookUnavailable, (await forInactive.Content.ReadFromJsonAsync<ApiError>(Web))?.Code);
    }

    [Theory]
    [InlineData("/api/books/lookup", "Isbn")]
    [InlineData("/api/books/lookup?isbn=978-604-2-00001-1&barcode=LB-000001", "Barcode")]
    [InlineData("/api/books/lookup?barcode=LB-000001&forCheckout=true", "ForCheckout")]
    [InlineData("/api/books/lookup?isbn=978-604-2-00001-1&userCode=RD001", "UserCode")]
    [InlineData("/api/books/lookup?isbn=---", "Isbn")]
    public async Task BE_204_BR_45_Lookup_InvalidQuery_Returns400WithFieldErrors(string url, string expectedField)
    {
        var response = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .GetAsync(url);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.Equal(ApiErrorCodes.ValidationFailed, error?.Code);
        Assert.NotNull(error?.FieldErrors);
        Assert.True(error.FieldErrors.ContainsKey(expectedField), $"Thiếu FieldErrors.{expectedField}");
    }

    // ================= GET /api/books/inventory/stats (BE-205, #50) =================

    [Fact]
    public async Task BE_205_InventoryStats_WithoutToken_Returns401_AndNonLibrarianOrLocked_Returns403()
    {
        var unauth = await _factory.CreateClient().Anonymous().GetAsync("/api/books/inventory/stats");
        Assert.Equal(HttpStatusCode.Unauthorized, unauth.StatusCode);

        var asReader = await _factory.CreateClient().AsRole(UserRole.Reader, _readerId).GetAsync("/api/books/inventory/stats");
        Assert.Equal(HttpStatusCode.Forbidden, asReader.StatusCode);

        var asAdmin = await _factory.CreateClient().AsRole(UserRole.Admin, _adminId).GetAsync("/api/books/inventory/stats");
        Assert.Equal(HttpStatusCode.Forbidden, asAdmin.StatusCode);

        int lockedLibrarianId;
        await using (var db = PostgresFixture.NewContext(_connectionString))
        {
            var lockedLibrarian = Seed.NewUser(UserRole.Librarian);
            lockedLibrarian.Status = UserStatus.Locked;
            lockedLibrarian.LockReason = "Khóa kiểm thử BE-205";
            lockedLibrarian.LockedAt = DateTimeOffset.UtcNow;
            db.Users.Add(lockedLibrarian);
            await db.SaveChangesAsync();
            lockedLibrarianId = IdConversion.ToContract(lockedLibrarian.UserId);
        }

        var asLocked = await _factory.CreateClient().AsRole(UserRole.Librarian, lockedLibrarianId).GetAsync("/api/books/inventory/stats");
        Assert.Equal(HttpStatusCode.Forbidden, asLocked.StatusCode);
        var lockedError = await asLocked.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.Equal(ApiErrorCodes.AccountLocked, lockedError?.Code);
    }

    [Fact]
    public async Task BE_205_FR_BOOK_01_D_07_InventoryStats_EmptyCopies_ReturnsAllZeros()
    {
        var response = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .GetAsync("/api/books/inventory/stats");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var stats = await response.Content.ReadFromJsonAsync<InventoryStatsDto>(Web);
        Assert.NotNull(stats);
        Assert.Equal(0, stats.TotalCopies);
        Assert.Equal(0, stats.AvailableCopies);
        Assert.Equal(0, stats.BorrowedOrReservedCopies);
        Assert.Equal(0, stats.DamagedCopies);
        Assert.Equal(0, stats.LostCopies);
    }

    [Fact]
    public async Task BE_205_FR_BOOK_01_BR_18_D_07_D_26_InventoryStats_CountsAllCopiesAcrossStatusesAndInactiveBooks()
    {
        await using (var db = PostgresFixture.NewContext(_connectionString))
        {
            var author = new Author { AuthorName = "Tác giả Thống kê" };
            var activeBook = new Book
            {
                Title = "Sách thống kê hoạt động",
                Isbn = "978-604-9-44444-1",
                CategoryId = _cnttCategory.CategoryId,
                Price = 100_000m,
                TotalCopies = 6,
                AvailableCopies = 2,
                IsActive = true,
                SearchText = TextNormalizer.BuildBookSearchText("Sách thống kê hoạt động", "978-604-9-44444-1", author.AuthorName, null)
            };
            activeBook.BookAuthors.Add(new BookAuthor { Author = author, AuthorOrder = 1 });
            activeBook.Copies.AddRange(
            [
                new BookCopy { Barcode = "LB-STAT-01", ConditionStatus = CopyCondition.Good, Status = CopyStatus.Available },
                new BookCopy { Barcode = "LB-STAT-02", ConditionStatus = CopyCondition.MinorDamage, Status = CopyStatus.Available },
                new BookCopy { Barcode = "LB-STAT-03", ConditionStatus = CopyCondition.Good, Status = CopyStatus.Borrowed },
                new BookCopy { Barcode = "LB-STAT-04", ConditionStatus = CopyCondition.Good, Status = CopyStatus.Reserved },
                new BookCopy { Barcode = "LB-STAT-05", ConditionStatus = CopyCondition.Damaged, Status = CopyStatus.Withdrawn },
                new BookCopy { Barcode = "LB-STAT-06", ConditionStatus = CopyCondition.Lost, Status = CopyStatus.Withdrawn }
            ]);

            var inactiveBook = new Book
            {
                Title = "Sách thống kê ngừng lưu thông",
                Isbn = "978-604-9-44444-2",
                CategoryId = _kinhTeCategory.CategoryId,
                Price = 90_000m,
                TotalCopies = 3,
                AvailableCopies = 1,
                IsActive = false,
                SearchText = TextNormalizer.BuildBookSearchText("Sách thống kê ngừng lưu thông", "978-604-9-44444-2", author.AuthorName, null)
            };
            inactiveBook.BookAuthors.Add(new BookAuthor { Author = author, AuthorOrder = 1 });
            inactiveBook.Copies.AddRange(
            [
                new BookCopy { Barcode = "LB-STAT-07", ConditionStatus = CopyCondition.Good, Status = CopyStatus.Available },
                new BookCopy { Barcode = "LB-STAT-08", ConditionStatus = CopyCondition.Damaged, Status = CopyStatus.Withdrawn },
                new BookCopy { Barcode = "LB-STAT-09", ConditionStatus = CopyCondition.Good, Status = CopyStatus.Withdrawn }
            ]);

            db.Books.AddRange(activeBook, inactiveBook);
            await db.SaveChangesAsync();
        }

        var response = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .GetAsync("/api/books/inventory/stats");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var stats = await response.Content.ReadFromJsonAsync<InventoryStatsDto>(Web);
        Assert.NotNull(stats);
        Assert.Equal(9, stats.TotalCopies);
        Assert.Equal(2, stats.AvailableCopies);
        Assert.Equal(2, stats.BorrowedOrReservedCopies);
        Assert.Equal(2, stats.DamagedCopies);
        Assert.Equal(1, stats.LostCopies);
    }

    // ================= GET /api/books/{id}/copies (#56) & PUT /api/books/copies/{barcode} (#57) — SYS-DF06 =================

    [Fact]
    public async Task SYS_DF06_GetBookCopies_Returns404ForMissingBook_AndReturnsOrderedCopiesWithShelfLocationFallback()
    {
        var librarian = _factory.CreateClient().AsRole(UserRole.Librarian, _librarianId);
        Assert.Equal(HttpStatusCode.NotFound, (await librarian.GetAsync("/api/books/999999/copies")).StatusCode);

        long bookId;
        await using (var db = PostgresFixture.NewContext(_connectionString))
        {
            var author = new Author { AuthorName = "TG Bản sao" };
            var book = new Book
            {
                Title = "Sách có nhiều bản sao",
                Isbn = "978-604-9-55555-1",
                CategoryId = _cnttCategory.CategoryId,
                ShelfLocation = "Tầng 1 · A3",
                Price = 100_000m,
                TotalCopies = 2,
                AvailableCopies = 2,
                IsActive = true,
                SearchText = TextNormalizer.BuildBookSearchText("Sách có nhiều bản sao", "978-604-9-55555-1", author.AuthorName, null)
            };
            book.BookAuthors.Add(new BookAuthor { Author = author, AuthorOrder = 1 });
            book.Copies.AddRange(
            [
                new BookCopy { Barcode = "LB-COPY-01", ConditionStatus = CopyCondition.Good, Status = CopyStatus.Available },
                new BookCopy { Barcode = "LB-COPY-02", ConditionStatus = CopyCondition.Damaged, Status = CopyStatus.Withdrawn, FloorLabel = "Kho", ShelfLabel = "K1", Notes = "Rách bìa" }
            ]);
            db.Books.Add(book);
            await db.SaveChangesAsync();
            bookId = book.BookId;
        }

        var response = await librarian.GetAsync($"/api/books/{bookId}/copies");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var copies = await response.Content.ReadFromJsonAsync<BookCopyDto[]>(Web);
        Assert.NotNull(copies);
        Assert.Equal(2, copies.Length);
        Assert.Equal("LB-COPY-01", copies[0].Barcode);
        Assert.Equal("Tầng 1 · A3", copies[0].ShelfLocation);
        Assert.Null(copies[0].Notes);
        Assert.Equal("LB-COPY-02", copies[1].Barcode);
        Assert.Equal("Kho · K1", copies[1].ShelfLocation);
        Assert.Equal("Rách bìa", copies[1].Notes);
    }

    [Fact]
    public async Task SYS_DF06_BR_09_BR_18_BR_36_UpdateBookCopy_UpdatesLocationConditionStockAndAudits()
    {
        var librarian = _factory.CreateClient().AsRole(UserRole.Librarian, _librarianId);

        long bookId;
        await using (var db = PostgresFixture.NewContext(_connectionString))
        {
            var author = new Author { AuthorName = "TG Sửa bản sao" };
            var book = new Book
            {
                Title = "Sách sửa bản sao",
                Isbn = "978-604-9-55555-2",
                CategoryId = _cnttCategory.CategoryId,
                ShelfLocation = "Tầng 1 · A1",
                Price = 150_000m,
                TotalCopies = 3,
                AvailableCopies = 1,
                IsActive = true,
                SearchText = TextNormalizer.BuildBookSearchText("Sách sửa bản sao", "978-604-9-55555-2", author.AuthorName, null)
            };
            book.BookAuthors.Add(new BookAuthor { Author = author, AuthorOrder = 1 });
            book.Copies.AddRange(
            [
                new BookCopy { Barcode = "LB-EDIT-01", ConditionStatus = CopyCondition.Good, Status = CopyStatus.Available },
                new BookCopy { Barcode = "LB-EDIT-02", ConditionStatus = CopyCondition.Good, Status = CopyStatus.Borrowed },
                new BookCopy { Barcode = "LB-EDIT-03", ConditionStatus = CopyCondition.Good, Status = CopyStatus.Reserved }
            ]);
            db.Books.Add(book);
            await db.SaveChangesAsync();
            bookId = book.BookId;
        }

        // 1. Đổi vị trí + ghi chú
        var locRes = await librarian.PutAsJsonAsync("/api/books/copies/lb-edit-01", new UpdateBookCopyRequest
        {
            ShelfLocation = "Tầng 2 · B4",
            Notes = "Chuyển kệ mới"
        }, Web);
        Assert.Equal(HttpStatusCode.OK, locRes.StatusCode);
        var locDto = await locRes.Content.ReadFromJsonAsync<BookCopyDto>(Web);
        Assert.NotNull(locDto);
        Assert.Equal("Tầng 2 · B4", locDto.ShelfLocation);
        Assert.Equal("Chuyển kệ mới", locDto.Notes);

        // 2. Báo hỏng thiếu ghi chú -> 400
        var missingNote = await librarian.PutAsJsonAsync("/api/books/copies/LB-EDIT-01", new UpdateBookCopyRequest
        {
            ConditionStatus = CopyCondition.Damaged,
            Notes = "  "
        }, Web);
        Assert.Equal(HttpStatusCode.BadRequest, missingNote.StatusCode);
        var missingErr = await missingNote.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.True(missingErr?.FieldErrors?.ContainsKey("Notes"));

        // 3. Báo hỏng có lý do -> Withdrawn + giảm AvailableCopies từ 1 về 0
        var dmgRes = await librarian.PutAsJsonAsync("/api/books/copies/LB-EDIT-01", new UpdateBookCopyRequest
        {
            ConditionStatus = CopyCondition.Damaged,
            Notes = "Bung gáy sách"
        }, Web);
        Assert.Equal(HttpStatusCode.OK, dmgRes.StatusCode);
        var dmgDto = await dmgRes.Content.ReadFromJsonAsync<BookCopyDto>(Web);
        Assert.Equal(CopyStatus.Withdrawn, dmgDto!.Status);
        Assert.Equal(CopyCondition.Damaged, dmgDto.ConditionStatus);
        Assert.Equal("Bung gáy sách", dmgDto.Notes);

        await using (var db = PostgresFixture.NewContext(_connectionString))
        {
            Assert.Equal(0, (await db.Books.SingleAsync(b => b.BookId == bookId)).AvailableCopies);
        }

        // 4. Khôi phục về Tốt -> Available + tăng AvailableCopies về 1 + xóa ghi chú
        var restoreRes = await librarian.PutAsJsonAsync("/api/books/copies/LB-EDIT-01", new UpdateBookCopyRequest
        {
            ConditionStatus = CopyCondition.Good,
            Notes = ""
        }, Web);
        Assert.Equal(HttpStatusCode.OK, restoreRes.StatusCode);
        var restoredDto = await restoreRes.Content.ReadFromJsonAsync<BookCopyDto>(Web);
        Assert.Equal(CopyStatus.Available, restoredDto!.Status);
        Assert.Equal(CopyCondition.Good, restoredDto.ConditionStatus);
        Assert.Null(restoredDto.Notes);

        // 5. Không đổi tình trạng bản đang Borrowed hoặc Reserved -> 409 COPY_NOT_AVAILABLE
        foreach (var blockedBarcode in new[] { "LB-EDIT-02", "LB-EDIT-03" })
        {
            var conflictRes = await librarian.PutAsJsonAsync($"/api/books/copies/{blockedBarcode}", new UpdateBookCopyRequest
            {
                ConditionStatus = CopyCondition.Lost,
                Notes = "Mất"
            }, Web);
            Assert.Equal(HttpStatusCode.Conflict, conflictRes.StatusCode);
            var conflictErr = await conflictRes.Content.ReadFromJsonAsync<ApiError>(Web);
            Assert.Equal(ApiErrorCodes.CopyNotAvailable, conflictErr?.Code);
        }

        // 6. Barcode không tồn tại -> 404; request rỗng -> 400
        Assert.Equal(HttpStatusCode.NotFound, (await librarian.PutAsJsonAsync("/api/books/copies/KHONG-TON-TAI", new UpdateBookCopyRequest
        {
            ShelfLocation = "K1"
        }, Web)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await librarian.PutAsJsonAsync("/api/books/copies/LB-EDIT-01", new UpdateBookCopyRequest(), Web)).StatusCode);

        await using (var db = PostgresFixture.NewContext(_connectionString))
        {
            Assert.Equal(1, (await db.Books.SingleAsync(b => b.BookId == bookId)).AvailableCopies);
            var audits = await db.AuditLogs.AsNoTracking()
                .Where(a => a.Action == AuditActions.CopyUpdated && a.EntityId == "LB-EDIT-01")
                .ToListAsync();
            Assert.Equal(3, audits.Count);
        }
    }

    private static CreateBookRequest NewCreateRequest(
        string isbn,
        string startBarcode,
        int copyCount = 2,
        string authorName = "Tác giả Mới",
        string categoryName = "Công nghệ thông tin",
        int? publishYear = null) => new()
    {
        PublishYear = publishYear,
        Title = "Sách kiểm thử " + isbn,
        Isbn = isbn,
        AuthorName = authorName,
        CategoryName = categoryName,
        Price = 120_000m,
        CopyCount = copyCount,
        StartBarcode = startBarcode,
        InitialCondition = CopyCondition.Good
    };

    private static UpdateBookRequest NewUpdateRequest(
        bool isActive = true,
        int additionalCopies = 0,
        string? startBarcode = null) => new()
    {
        Title = "Sách cập nhật kiểm thử",
        AuthorName = "Tác giả Cập nhật",
        CategoryName = "Công nghệ thông tin",
        Price = 150_000m,
        IsActive = isActive,
        AdditionalCopies = additionalCopies,
        StartBarcode = startBarcode,
        InitialCondition = CopyCondition.Good
    };
}
