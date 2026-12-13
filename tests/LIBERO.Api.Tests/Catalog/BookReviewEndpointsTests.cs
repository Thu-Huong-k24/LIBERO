using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Persistence;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Books;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Loans;
using LIBERO.Contracts.Reviews;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LIBERO.Api.Tests.Catalog;

/// <summary>
/// BE-208: kiểm thử tích hợp trên PostgreSQL thật cho <c>GET /api/books/{id}/reviews</c> (#30),
/// <c>POST /api/books/{id}/reviews</c> (#31) và <c>BookDetailDto.CanReview</c> (#14) — UC-09, BR-10, BR-24, BR-32.
/// </summary>
[Collection(PostgresFixture.CollectionName)]
public class BookReviewEndpointsTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private string _connectionString = null!;
    private PostgresApiFactory _factory = null!;
    private int _reader1Id;
    private int _reader2Id;
    private int _reader3Id;
    private int _librarianId;
    private int _adminId;
    private int _bookId;
    private long _copyId;
    private int _inactiveBookId;

    public async Task InitializeAsync()
    {
        _connectionString = await postgres.CreateMigratedDatabaseAsync();
        _factory = new PostgresApiFactory(_connectionString);

        await using var db = PostgresFixture.NewContext(_connectionString);
        var r1 = Seed.NewUser(UserRole.Reader);
        r1.FullName = "Độc giả Một";
        var r2 = Seed.NewUser(UserRole.Reader);
        r2.FullName = "Độc giả Hai";
        var r3 = Seed.NewUser(UserRole.Reader);
        r3.FullName = "Độc giả Ba";
        var lib = Seed.NewUser(UserRole.Librarian);
        var adm = Seed.NewUser(UserRole.Admin);
        db.Users.AddRange(r1, r2, r3, lib, adm);

        var (book, copies) = await Seed.AddBookWithCopiesAsync(db, copies: 2);
        var (inactiveBook, _) = await Seed.AddBookWithCopiesAsync(db, copies: 1);
        inactiveBook.IsActive = false;

        await db.SaveChangesAsync();

        _reader1Id = IdConversion.ToContract(r1.UserId);
        _reader2Id = IdConversion.ToContract(r2.UserId);
        _reader3Id = IdConversion.ToContract(r3.UserId);
        _librarianId = IdConversion.ToContract(lib.UserId);
        _adminId = IdConversion.ToContract(adm.UserId);
        _bookId = IdConversion.ToContract(book.BookId);
        _copyId = copies[0].BookCopyId;
        _inactiveBookId = IdConversion.ToContract(inactiveBook.BookId);
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Auth_And_NotFound_Checks_On_Get_And_Post_Reviews()
    {
        var anon = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync($"/api/books/{_bookId}/reviews")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.PostAsJsonAsync($"/api/books/{_bookId}/reviews", new CreateReviewRequest { Rating = 5, Comment = "Tốt" }, Web)).StatusCode);

        var admin = _factory.CreateClient().AsRole(UserRole.Admin, _adminId);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync($"/api/books/{_bookId}/reviews")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await admin.PostAsJsonAsync($"/api/books/{_bookId}/reviews", new CreateReviewRequest { Rating = 5, Comment = "Tốt" }, Web)).StatusCode);

        var librarian = _factory.CreateClient().AsRole(UserRole.Librarian, _librarianId);
        Assert.Equal(HttpStatusCode.OK, (await librarian.GetAsync($"/api/books/{_bookId}/reviews")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await librarian.GetAsync($"/api/books/{_inactiveBookId}/reviews")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await librarian.PostAsJsonAsync($"/api/books/{_bookId}/reviews", new CreateReviewRequest { Rating = 5, Comment = "Tốt" }, Web)).StatusCode);

        var reader = _factory.CreateClient().AsRole(UserRole.Reader, _reader1Id);
        Assert.Equal(HttpStatusCode.NotFound, (await reader.GetAsync("/api/books/999999/reviews")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await reader.GetAsync("/api/books/0/reviews")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await reader.GetAsync($"/api/books/{_inactiveBookId}/reviews")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await reader.PostAsJsonAsync($"/api/books/{_inactiveBookId}/reviews", new CreateReviewRequest { Rating = 5, Comment = "Tốt" }, Web)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await reader.PostAsJsonAsync("/api/books/999999/reviews", new CreateReviewRequest { Rating = 5, Comment = "Tốt" }, Web)).StatusCode);

        // ACCOUNT_LOCKED vẫn bị chặn 403 trên POST
        await using (var db = PostgresFixture.NewContext(_connectionString))
        {
            var u = await db.Users.SingleAsync(x => x.UserId == IdConversion.ToDb(_reader1Id));
            u.Status = UserStatus.Locked;
            u.LockReason = "Khóa test";
            u.LockedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync();
        }
        var lockedRes = await reader.PostAsJsonAsync($"/api/books/{_bookId}/reviews", new CreateReviewRequest { Rating = 5, Comment = "Tốt" }, Web);
        Assert.Equal(HttpStatusCode.Forbidden, lockedRes.StatusCode);
        var lockedErr = await lockedRes.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.Equal(ApiErrorCodes.AccountLocked, lockedErr?.Code);
    }

    [Fact]
    public async Task BR_10_ReaderWithoutReturnedLoan_Gets409ReviewNotAllowed_And_CanReviewFalse()
    {
        // Reader 1 chưa mượn lần nào -> CanReview = false, POST -> 409 REVIEW_NOT_ALLOWED
        var c1 = _factory.CreateClient().AsRole(UserRole.Reader, _reader1Id);
        var detail1 = await c1.GetFromJsonAsync<BookDetailDto>($"/api/books/{_bookId}", Web);
        Assert.False(detail1!.CanReview);

        var res1 = await c1.PostAsJsonAsync($"/api/books/{_bookId}/reviews",
            new CreateReviewRequest { Rating = 5, Comment = "Chưa mượn nhưng đánh giá" }, Web);
        await AssertReviewNotAllowedAsync(res1);

        // Reader 2 đang mượn (Borrowed, chưa trả) -> CanReview = false, POST -> 409 REVIEW_NOT_ALLOWED
        await AddLoanAsync(_reader2Id, returned: false);
        var c2 = _factory.CreateClient().AsRole(UserRole.Reader, _reader2Id);
        var detail2 = await c2.GetFromJsonAsync<BookDetailDto>($"/api/books/{_bookId}", Web);
        Assert.False(detail2!.CanReview);

        var res2 = await c2.PostAsJsonAsync($"/api/books/{_bookId}/reviews",
            new CreateReviewRequest { Rating = 4, Comment = "Đang mượn chưa trả" }, Web);
        await AssertReviewNotAllowedAsync(res2);
    }

    [Fact]
    public async Task UC_09_BR_10_BR_24_CreateReview_UpdatesRatingAverage_And_CanReviewLifecycle()
    {
        await AddLoanAsync(_reader1Id, returned: true);
        await AddLoanAsync(_reader2Id, returned: true);
        await AddLoanAsync(_reader3Id, returned: true);

        var c1 = _factory.CreateClient().AsRole(UserRole.Reader, _reader1Id);
        var c2 = _factory.CreateClient().AsRole(UserRole.Reader, _reader2Id);
        var c3 = _factory.CreateClient().AsRole(UserRole.Reader, _reader3Id);

        // Trước khi đánh giá: CanReview == true
        var before = await c1.GetFromJsonAsync<BookDetailDto>($"/api/books/{_bookId}", Web);
        Assert.True(before!.CanReview);

        // Gửi đánh giá 5 sao kèm khoảng trắng đầu/cuối -> trim nhận xét, trả 201
        var p1 = await c1.PostAsJsonAsync($"/api/books/{_bookId}/reviews",
            new CreateReviewRequest { Rating = 5, Comment = "  Sách rất hay và dễ hiểu!  " }, Web);
        Assert.Equal(HttpStatusCode.Created, p1.StatusCode);
        var r1 = await p1.Content.ReadFromJsonAsync<ReviewDto>(Web);
        Assert.NotNull(r1);
        Assert.Equal(_bookId, r1!.BookId);
        Assert.Equal("Độc giả Một", r1.ReaderName);
        Assert.Equal(5, r1.Rating);
        Assert.Equal("Sách rất hay và dễ hiểu!", r1.Comment);

        // Sau khi đánh giá: CanReview -> false; gửi lại lần 2 -> 409 REVIEW_NOT_ALLOWED
        var after = await c1.GetFromJsonAsync<BookDetailDto>($"/api/books/{_bookId}", Web);
        Assert.False(after!.CanReview);
        Assert.Equal(5.00m, after.RatingAverage);

        var dup = await c1.PostAsJsonAsync($"/api/books/{_bookId}/reviews",
            new CreateReviewRequest { Rating = 1, Comment = "Đánh giá lần 2" }, Web);
        await AssertReviewNotAllowedAsync(dup);

        // Reader 2 (4 sao) & Reader 3 (4 sao) -> RatingAverage = (5 + 4 + 4) / 3 = 4.33
        Assert.Equal(HttpStatusCode.Created, (await c2.PostAsJsonAsync($"/api/books/{_bookId}/reviews",
            new CreateReviewRequest { Rating = 4, Comment = "Nội dung ổn" }, Web)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await c3.PostAsJsonAsync($"/api/books/{_bookId}/reviews",
            new CreateReviewRequest { Rating = 4, Comment = "Khá chi tiết" }, Web)).StatusCode);

        var detailAfterThree = await c2.GetFromJsonAsync<BookDetailDto>($"/api/books/{_bookId}", Web);
        Assert.Equal(4.33m, detailAfterThree!.RatingAverage);

        // Kiểm tra GET /reviews mới nhất trước, phân trang, và không lộ Email/IdentityNumber
        var page1 = await c1.GetFromJsonAsync<PagedResult<ReviewDto>>($"/api/books/{_bookId}/reviews?page=1&pageSize=2", Web);
        Assert.Equal(3, page1!.TotalCount);
        Assert.Equal(2, page1.Items.Count);
        Assert.Equal("Độc giả Ba", page1.Items[0].ReaderName);
        Assert.Equal("Độc giả Hai", page1.Items[1].ReaderName);

        var page2 = await c1.GetFromJsonAsync<PagedResult<ReviewDto>>($"/api/books/{_bookId}/reviews?page=2&pageSize=2", Web);
        Assert.Equal(3, page2!.TotalCount);
        Assert.Single(page2.Items);
        Assert.Equal("Độc giả Một", page2.Items[0].ReaderName);

        var rawJson = await (await c1.GetAsync($"/api/books/{_bookId}/reviews")).Content.ReadAsStringAsync();
        Assert.DoesNotContain("@test.local", rawJson);
    }

    [Fact]
    public async Task BR_24_BR_45_InvalidReviewInputs_Return400WithFieldErrors_AndBoundary1000Succeeds()
    {
        await AddLoanAsync(_reader1Id, returned: true);
        var client = _factory.CreateClient().AsRole(UserRole.Reader, _reader1Id);

        foreach (var badRating in new[] { 0, 6 })
        {
            var r = await client.PostAsJsonAsync($"/api/books/{_bookId}/reviews",
                new CreateReviewRequest { Rating = badRating, Comment = "Hợp lệ" }, Web);
            Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
            var err = await r.Content.ReadFromJsonAsync<ApiError>(Web);
            Assert.True(err!.FieldErrors!.ContainsKey(nameof(CreateReviewRequest.Rating)));
        }

        foreach (var badComment in new[] { "", "   ", new string('a', ValidationLimits.ReviewCommentMaxLength + 1) })
        {
            var r = await client.PostAsJsonAsync($"/api/books/{_bookId}/reviews",
                new CreateReviewRequest { Rating = 5, Comment = badComment }, Web);
            Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
            var err = await r.Content.ReadFromJsonAsync<ApiError>(Web);
            Assert.True(err!.FieldErrors!.ContainsKey(nameof(CreateReviewRequest.Comment)));
        }

        // Phân trang không hợp lệ ở GET -> 400 VALIDATION_FAILED
        var badPage = await client.GetAsync($"/api/books/{_bookId}/reviews?page=0");
        Assert.Equal(HttpStatusCode.BadRequest, badPage.StatusCode);
        var pageErr = await badPage.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.True(pageErr!.FieldErrors!.ContainsKey(nameof(PagedQuery.Page)));

        var badSize = await client.GetAsync($"/api/books/{_bookId}/reviews?pageSize=200");
        Assert.Equal(HttpStatusCode.BadRequest, badSize.StatusCode);
        var sizeErr = await badSize.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.True(sizeErr!.FieldErrors!.ContainsKey(nameof(PagedQuery.PageSize)));

        // Biên tối đa 1000 ký tự -> 201 Created
        var maxComment = new string('b', ValidationLimits.ReviewCommentMaxLength);
        var ok = await client.PostAsJsonAsync($"/api/books/{_bookId}/reviews",
            new CreateReviewRequest { Rating = 3, Comment = maxComment }, Web);
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);
    }

    [Fact]
    public async Task BR_10_BR_24_ConcurrentReviews_SameUserConflictAndDifferentUsersAccurateAverage()
    {
        await AddLoanAsync(_reader1Id, returned: true);
        await AddLoanAsync(_reader2Id, returned: true);
        await AddLoanAsync(_reader3Id, returned: true);

        var c1 = _factory.CreateClient().AsRole(UserRole.Reader, _reader1Id);
        var c2 = _factory.CreateClient().AsRole(UserRole.Reader, _reader2Id);
        var c3 = _factory.CreateClient().AsRole(UserRole.Reader, _reader3Id);

        // Hai request đồng thời từ cùng một độc giả -> đúng 1 cái 201, 1 cái 409 REVIEW_NOT_ALLOWED
        var sameUserResults = await Concurrent.RunTogetherAsync(
            () => c1.PostAsJsonAsync($"/api/books/{_bookId}/reviews", new CreateReviewRequest { Rating = 5, Comment = "Lần A" }, Web),
            () => c1.PostAsJsonAsync($"/api/books/{_bookId}/reviews", new CreateReviewRequest { Rating = 4, Comment = "Lần B" }, Web));

        Assert.Single(sameUserResults, r => r.StatusCode == HttpStatusCode.Created);
        var conflict = Assert.Single(sameUserResults, r => r.StatusCode == HttpStatusCode.Conflict);
        await AssertReviewNotAllowedAsync(conflict);

        // Hai độc giả khác nhau đánh giá đồng thời -> đều 201 và RatingAverage chính xác (không mất cập nhật)
        var diffUserResults = await Concurrent.RunTogetherAsync(
            () => c2.PostAsJsonAsync($"/api/books/{_bookId}/reviews", new CreateReviewRequest { Rating = 2, Comment = "Bình thường" }, Web),
            () => c3.PostAsJsonAsync($"/api/books/{_bookId}/reviews", new CreateReviewRequest { Rating = 3, Comment = "Khá ổn" }, Web));

        Assert.All(diffUserResults, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        var list = await c1.GetFromJsonAsync<PagedResult<ReviewDto>>($"/api/books/{_bookId}/reviews", Web);
        var winnerRating = list!.Items.Single(x => x.ReaderName == "Độc giả Một").Rating;
        var expectedAvg = Math.Round((winnerRating + 2m + 3m) / 3m, 2, MidpointRounding.AwayFromZero);

        var detail = await c2.GetFromJsonAsync<BookDetailDto>($"/api/books/{_bookId}", Web);
        Assert.Equal(expectedAvg, detail!.RatingAverage);
    }

    private async Task AddLoanAsync(int contractReaderId, bool returned)
    {
        await using var db = PostgresFixture.NewContext(_connectionString);
        var borrowAt = DateTimeOffset.UtcNow.AddDays(-7);
        db.Loans.Add(new Loan
        {
            UserId = IdConversion.ToDb(contractReaderId),
            BookCopyId = _copyId,
            BorrowDate = borrowAt,
            DueDate = borrowAt.AddDays(14),
            ReturnDate = returned ? borrowAt.AddDays(3) : null,
            ReturnCondition = returned ? ReturnCondition.Good : null,
            Status = returned ? LoanStatus.Returned : LoanStatus.Borrowed
        });
        await db.SaveChangesAsync();
    }

    private static async Task AssertReviewNotAllowedAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var err = await response.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.NotNull(err);
        Assert.Equal(409, err!.Status);
        Assert.Equal(ApiErrorCodes.ReviewNotAllowed, err.Code);
        Assert.False(string.IsNullOrWhiteSpace(err.Message));
    }
}
