using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using LIBERO.Api.Auditing;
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
/// BE-210: kiểm thử tích hợp trên PostgreSQL thật cho <c>POST /api/books/{id}/cover</c>
/// (CONTRACT_MAPPING #52, FR-BOOK-04, BR-22, BR-32, BR-36, BR-43, BR-45, D-08).
/// </summary>
[Collection(PostgresFixture.CollectionName)]
public class BookCoverEndpointsTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private string _connectionString = null!;
    private string _coversDir = null!;
    private PostgresApiFactory _factory = null!;
    private int _readerId;
    private int _librarianId;
    private int _adminId;
    private int _bookId;
    private int _inactiveBookId;

    public async Task InitializeAsync()
    {
        _connectionString = await postgres.CreateMigratedDatabaseAsync();
        _coversDir = Path.Combine(Path.GetTempPath(), "libero-covers-test-" + Guid.NewGuid().ToString("N"));
        _factory = new PostgresApiFactory(
            _connectionString,
            new Dictionary<string, string?> { ["Covers:StoragePath"] = _coversDir });

        await using var db = PostgresFixture.NewContext(_connectionString);

        var reader = Seed.NewUser(UserRole.Reader);
        var librarian = Seed.NewUser(UserRole.Librarian);
        var admin = Seed.NewUser(UserRole.Admin);
        db.Users.AddRange(reader, librarian, admin);

        var category = new Category { CategoryName = "Công nghệ phần mềm", IsActive = true };
        db.Categories.Add(category);
        await db.SaveChangesAsync();

        _readerId = IdConversion.ToContract(reader.UserId);
        _librarianId = IdConversion.ToContract(librarian.UserId);
        _adminId = IdConversion.ToContract(admin.UserId);

        var activeBook = await Seed.AddCatalogBookAsync(
            db,
            title: "Clean Architecture",
            isbn: "978-0-13-449416-6",
            authorName: "Robert C. Martin",
            category: category,
            totalCopies: 3,
            availableCopies: 3,
            callNumber: "005.1 MAR",
            isActive: true);

        var inactiveBook = await Seed.AddCatalogBookAsync(
            db,
            title: "Sách ngừng lưu thông",
            isbn: "978-0-13-449416-7",
            authorName: "Robert C. Martin",
            category: category,
            totalCopies: 1,
            availableCopies: 1,
            callNumber: "005.1 OLD",
            isActive: false);

        _bookId = IdConversion.ToContract(activeBook.BookId);
        _inactiveBookId = IdConversion.ToContract(inactiveBook.BookId);
    }

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
        if (Directory.Exists(_coversDir))
            Directory.Delete(_coversDir, recursive: true);
    }

    [Fact]
    public async Task BE_210_UploadCover_WithoutToken_Returns401_AndNonLibrarianOrLocked_Returns403()
    {
        var unauth = await _factory.CreateClient().Anonymous()
            .PostAsync($"/api/books/{_bookId}/cover", BuildMultipart("cover.png", "image/png", PngBytes()));
        Assert.Equal(HttpStatusCode.Unauthorized, unauth.StatusCode);

        var asReader = await _factory.CreateClient().AsRole(UserRole.Reader, _readerId)
            .PostAsync($"/api/books/{_bookId}/cover", BuildMultipart("cover.png", "image/png", PngBytes()));
        Assert.Equal(HttpStatusCode.Forbidden, asReader.StatusCode);

        var asAdmin = await _factory.CreateClient().AsRole(UserRole.Admin, _adminId)
            .PostAsync($"/api/books/{_bookId}/cover", BuildMultipart("cover.png", "image/png", PngBytes()));
        Assert.Equal(HttpStatusCode.Forbidden, asAdmin.StatusCode);

        int lockedLibrarianId;
        await using (var db = PostgresFixture.NewContext(_connectionString))
        {
            var locked = Seed.NewUser(UserRole.Librarian);
            locked.Status = UserStatus.Locked;
            locked.LockReason = "Khóa kiểm thử BE-210";
            locked.LockedAt = DateTimeOffset.UtcNow;
            db.Users.Add(locked);
            await db.SaveChangesAsync();
            lockedLibrarianId = IdConversion.ToContract(locked.UserId);
        }

        var asLocked = await _factory.CreateClient().AsRole(UserRole.Librarian, lockedLibrarianId)
            .PostAsync($"/api/books/{_bookId}/cover", BuildMultipart("cover.png", "image/png", PngBytes()));
        Assert.Equal(HttpStatusCode.Forbidden, asLocked.StatusCode);
        var lockedError = await asLocked.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.Equal(ApiErrorCodes.AccountLocked, lockedError?.Code);
    }

    [Theory]
    [InlineData("999999")]
    [InlineData("0")]
    [InlineData("-1")]
    public async Task BE_210_BR_43_UploadCover_NotFoundOrInvalidId_Returns404ApiError(string id)
    {
        var response = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .PostAsync($"/api/books/{id}/cover", BuildMultipart("cover.png", "image/png", PngBytes()));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.NotNull(error);
        Assert.Equal(404, error.Status);
        Assert.False(string.IsNullOrWhiteSpace(error.Message));
        Assert.Empty(Directory.GetFiles(_coversDir));
    }

    [Theory]
    [InlineData("cover.jpg", "image/jpeg", ".jpg", "image/jpeg")]
    [InlineData("cover.jpeg", "image/jpeg", ".jpg", "image/jpeg")]
    [InlineData("cover.png", "image/png", ".png", "image/png")]
    [InlineData("cover.webp", "image/webp", ".webp", "image/webp")]
    [InlineData("no-ctype.png", "application/octet-stream", ".png", "image/png")]
    public async Task BE_210_FR_BOOK_04_BR_22_BR_36_UploadCover_SupportedFormats_SavesServesUpdatesQueriesAndWritesAudit(
        string fileName,
        string requestContentType,
        string expectedExt,
        string expectedServedMime)
    {
        var payload = fileName.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
            ? PngBytes(256)
            : fileName.EndsWith(".webp", StringComparison.OrdinalIgnoreCase)
                ? WebpBytes(256)
                : JpegBytes(256);

        var librarianClient = _factory.CreateClient().AsRole(UserRole.Librarian, _librarianId);
        var uploadResp = await librarianClient.PostAsync(
            $"/api/books/{_bookId}/cover",
            BuildMultipart(fileName, requestContentType, payload));

        Assert.Equal(HttpStatusCode.OK, uploadResp.StatusCode);
        var detail = await uploadResp.Content.ReadFromJsonAsync<BookDetailDto>(Web);
        Assert.NotNull(detail);
        Assert.Equal(_bookId, detail.BookId);
        Assert.Equal("Clean Architecture", detail.Title);
        Assert.Equal("Robert C. Martin", detail.AuthorName);
        Assert.Equal("Công nghệ phần mềm", detail.CategoryName);
        Assert.NotNull(detail.CoverImageUrl);
        Assert.StartsWith("/covers/", detail.CoverImageUrl, StringComparison.Ordinal);
        Assert.EndsWith(expectedExt, detail.CoverImageUrl, StringComparison.Ordinal);

        // File ảnh phải đọc được qua HTTP static endpoint (không cần JWT) và khớp nguyên văn byte đã upload.
        var servedResp = await _factory.CreateClient().Anonymous().GetAsync(detail.CoverImageUrl);
        Assert.Equal(HttpStatusCode.OK, servedResp.StatusCode);
        Assert.Equal(expectedServedMime, servedResp.Content.Headers.ContentType?.MediaType);
        Assert.Equal(payload, await servedResp.Content.ReadAsByteArrayAsync());

        // GET chi tiết và tìm kiếm đều phản ánh CoverImageUrl mới.
        var fetchedDetail = await _factory.CreateClient()
            .AsRole(UserRole.Reader, _readerId)
            .GetFromJsonAsync<BookDetailDto>($"/api/books/{_bookId}", Web);
        Assert.Equal(detail.CoverImageUrl, fetchedDetail?.CoverImageUrl);

        var search = await _factory.CreateClient()
            .AsRole(UserRole.Reader, _readerId)
            .GetFromJsonAsync<PagedResult<BookSummaryDto>>("/api/books/search?query=Clean%20Architecture", Web);
        Assert.Contains(search!.Items, b => b.BookId == _bookId && b.CoverImageUrl == detail.CoverImageUrl);

        await using var db = PostgresFixture.NewContext(_connectionString);
        var dbBook = await db.Books.AsNoTracking().SingleAsync(b => b.BookId == IdConversion.ToDb(_bookId));
        Assert.Equal(detail.CoverImageUrl, dbBook.CoverImageUrl);

        var audit = await db.AuditLogs.AsNoTracking()
            .Where(a => a.Action == AuditActions.BookUpdated && a.EntityType == "Book" && a.EntityId == _bookId.ToString())
            .OrderByDescending(a => a.AuditLogId)
            .FirstAsync();
        Assert.Equal(_librarianId, audit.UserId);
        Assert.Contains(detail.CoverImageUrl, audit.Details);
    }

    [Fact]
    public async Task BE_210_FR_BOOK_04_ReplaceCover_DeletesOldLocalFile_AndAllowsInactiveBook()
    {
        var client = _factory.CreateClient().AsRole(UserRole.Librarian, _librarianId);

        var firstResp = await client.PostAsync(
            $"/api/books/{_bookId}/cover",
            BuildMultipart("first.png", "image/png", PngBytes(128)));
        Assert.Equal(HttpStatusCode.OK, firstResp.StatusCode);
        var firstUrl = (await firstResp.Content.ReadFromJsonAsync<BookDetailDto>(Web))!.CoverImageUrl!;
        var firstPath = Path.Combine(_coversDir, Path.GetFileName(firstUrl));
        Assert.True(File.Exists(firstPath));

        var secondPayload = JpegBytes(200);
        var secondResp = await client.PostAsync(
            $"/api/books/{_bookId}/cover",
            BuildMultipart("second.jpg", "image/jpeg", secondPayload));
        Assert.Equal(HttpStatusCode.OK, secondResp.StatusCode);
        var secondUrl = (await secondResp.Content.ReadFromJsonAsync<BookDetailDto>(Web))!.CoverImageUrl!;
        var secondPath = Path.Combine(_coversDir, Path.GetFileName(secondUrl));

        Assert.NotEqual(firstUrl, secondUrl);
        Assert.False(File.Exists(firstPath));
        Assert.True(File.Exists(secondPath));

        // Sách ngừng lưu thông (IsActive = false) thủ thư vẫn cập nhật ảnh bìa được (BR-21).
        var inactiveResp = await client.PostAsync(
            $"/api/books/{_inactiveBookId}/cover",
            BuildMultipart("inactive.webp", "image/webp", WebpBytes(64)));
        Assert.Equal(HttpStatusCode.OK, inactiveResp.StatusCode);
        var inactiveDto = await inactiveResp.Content.ReadFromJsonAsync<BookDetailDto>(Web);
        Assert.False(inactiveDto!.IsActive);
        Assert.StartsWith("/covers/", inactiveDto.CoverImageUrl, StringComparison.Ordinal);
    }

    [Fact]
    public async Task BE_210_BR_22_UploadCover_ExactlyFiveMegabytes_Succeeds()
    {
        var exact5Mb = PngBytes(checked((int)ValidationLimits.CoverImageMaxBytes));

        var response = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .PostAsync($"/api/books/{_bookId}/cover", BuildMultipart("exact5mb.png", "image/png", exact5Mb));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var detail = await response.Content.ReadFromJsonAsync<BookDetailDto>(Web);
        Assert.NotNull(detail?.CoverImageUrl);
    }

    [Fact]
    public async Task BE_210_BR_22_BR_45_UploadCover_ExceedingFiveMegabytes_Returns400AndDoesNotSave()
    {
        var tooLarge = PngBytes(checked((int)ValidationLimits.CoverImageMaxBytes) + 1);

        var response = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .PostAsync($"/api/books/{_bookId}/cover", BuildMultipart("huge.png", "image/png", tooLarge));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.NotNull(error);
        Assert.Equal(400, error.Status);
        Assert.Equal(ApiErrorCodes.ValidationFailed, error.Code);
        Assert.Contains("Ảnh vượt quá 5 MB", error.Message, StringComparison.Ordinal);
        Assert.NotNull(error.FieldErrors);
        Assert.True(error.FieldErrors.ContainsKey("File"));
        Assert.Contains("Ảnh vượt quá 5 MB", error.FieldErrors["File"][0], StringComparison.Ordinal);
        Assert.Empty(Directory.GetFiles(_coversDir));
    }

    [Fact]
    public async Task BE_210_BR_22_BR_45_UploadCover_InvalidFileOrFormatOrSpoofedBytes_Returns400WithFieldErrors()
    {
        var client = _factory.CreateClient().AsRole(UserRole.Librarian, _librarianId);

        // 1. Multipart thiếu trường file
        using var noFileForm = new MultipartFormDataContent();
        noFileForm.Add(new StringContent("note"), "other");
        await AssertValidation400Async(await client.PostAsync($"/api/books/{_bookId}/cover", noFileForm));

        // 2. Tệp 0 byte
        await AssertValidation400Async(await client.PostAsync(
            $"/api/books/{_bookId}/cover",
            BuildMultipart("empty.png", "image/png", [])));

        // 3. Đuôi không hợp lệ (.gif, .txt, .svg) kể cả khi nội dung mang header PNG
        await AssertValidation400Async(await client.PostAsync(
            $"/api/books/{_bookId}/cover",
            BuildMultipart("anim.gif", "image/gif", PngBytes())));
        await AssertValidation400Async(await client.PostAsync(
            $"/api/books/{_bookId}/cover",
            BuildMultipart("note.txt", "text/plain", Encoding.UTF8.GetBytes("hello"))));
        await AssertValidation400Async(await client.PostAsync(
            $"/api/books/{_bookId}/cover",
            BuildMultipart("vector.svg", "image/svg+xml", Encoding.UTF8.GetBytes("<svg/>"))));

        // 4. Content-Type lệch với đuôi tệp
        await AssertValidation400Async(await client.PostAsync(
            $"/api/books/{_bookId}/cover",
            BuildMultipart("cover.png", "image/jpeg", PngBytes())));

        // 5. Giả mạo đuôi .jpg nhưng nội dung là text hoặc byte PNG
        await AssertValidation400Async(await client.PostAsync(
            $"/api/books/{_bookId}/cover",
            BuildMultipart("fake.jpg", "image/jpeg", Encoding.UTF8.GetBytes("not a jpeg"))));
        await AssertValidation400Async(await client.PostAsync(
            $"/api/books/{_bookId}/cover",
            BuildMultipart("mismatch.jpg", "image/jpeg", PngBytes())));

        // 6. Không gửi multipart/form-data -> 415 ApiError
        var wrongMedia = await client.PostAsJsonAsync($"/api/books/{_bookId}/cover", new { }, Web);
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, wrongMedia.StatusCode);
        var mediaError = await wrongMedia.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.Equal(415, mediaError?.Status);

        Assert.Empty(Directory.GetFiles(_coversDir));
    }

    private static async Task AssertValidation400Async(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.NotNull(error);
        Assert.Equal(400, error.Status);
        Assert.Equal(ApiErrorCodes.ValidationFailed, error.Code);
        Assert.NotNull(error.FieldErrors);
        Assert.True(error.FieldErrors.ContainsKey("File"), "Thiếu FieldErrors.File");
    }

    private static MultipartFormDataContent BuildMultipart(string fileName, string contentType, byte[] bytes)
    {
        var form = new MultipartFormDataContent();
        var content = new ByteArrayContent(bytes);
        if (!string.IsNullOrWhiteSpace(contentType))
            content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
        form.Add(content, "file", fileName);
        return form;
    }

    private static byte[] JpegBytes(int totalLength = 64)
    {
        var bytes = new byte[Math.Max(totalLength, 4)];
        bytes[0] = 0xFF;
        bytes[1] = 0xD8;
        bytes[2] = 0xFF;
        bytes[3] = 0xE0;
        return bytes;
    }

    private static byte[] PngBytes(int totalLength = 64)
    {
        byte[] header = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        var bytes = new byte[Math.Max(totalLength, header.Length)];
        header.CopyTo(bytes, 0);
        return bytes;
    }

    private static byte[] WebpBytes(int totalLength = 64)
    {
        var bytes = new byte[Math.Max(totalLength, 12)];
        "RIFF"u8.CopyTo(bytes);
        "WEBP"u8.CopyTo(bytes.AsSpan(8, 4));
        return bytes;
    }
}
