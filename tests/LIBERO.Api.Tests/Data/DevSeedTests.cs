using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LIBERO.Api.Persistence;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Auth;
using LIBERO.Contracts.Books;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LIBERO.Api.Tests.Data;

/// <summary>
/// BE-007: <c>database/dev-seed/0001_dev_seed.sql</c> chạy bằng <c>psql</c> thật (đúng cách README hướng dẫn) trên DB tạo từ script schema chuẩn.
/// Kiểm: rào chắn chống chạy nhầm, dữ liệu đủ và nhất quán, chạy lại an toàn, tài khoản demo đăng nhập được bằng API thật.
/// </summary>
[Collection(PostgresFixture.CollectionName)]
public class DevSeedTests(PostgresFixture postgres)
{
    private const string DemoPassword = "12345678";
    private const string AllowSeed = "SET libero.allow_dev_seed = 'on'";
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static string Script => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "DevSeed", "0001_dev_seed.sql"));

    // ---------- Rào chắn "chỉ cho Development" ----------

    [Theory]
    [InlineData(true)] // đúng như README: ON_ERROR_STOP
    [InlineData(false)] // trường hợp xấu nhất: psql mặc định tiếp tục chạy sau lỗi
    public async Task D_A5_WithoutTheGuardVariable_NothingIsWritten(bool onErrorStop)
    {
        var db = await postgres.CreateScriptDatabaseAsync();

        var (exit, _, stderr) = await postgres.RunPsqlAsync(db, Script, onErrorStop);

        Assert.Contains("dev-seed bị chặn", stderr);
        if (onErrorStop)
            Assert.NotEqual(0, exit);
        var counts = await CountsAsync(db);
        Assert.Equal((0, 0, 0, 0, 0), counts);
    }

    [Fact]
    public async Task D_A5_GuardVariableWithAnyOtherValue_IsRefused()
    {
        var db = await postgres.CreateScriptDatabaseAsync();

        var (_, _, stderr) = await postgres.RunPsqlAsync(db, Script, onErrorStop: true, "SET libero.allow_dev_seed = 'yes'");

        Assert.Contains("dev-seed bị chặn", stderr);
        Assert.Equal((0, 0, 0, 0, 0), await CountsAsync(db));
    }

    // ---------- Dữ liệu ----------

    [Fact]
    public async Task D_A5_Seed_CreatesCategoriesBooksCopiesAndUsers()
    {
        var db = await SeededDatabaseAsync();

        var (categories, users, books, copies, bookAuthors) = await CountsAsync(db);
        Assert.Equal(30, categories); // backlog BE-007: 30 thể loại
        Assert.Equal(5, users);
        Assert.Equal(12, books);
        Assert.Equal(33, copies);
        Assert.Equal(12, bookAuthors);

        await using var ctx = PostgresFixture.NewContext(db);
        var roles = await ctx.Users.GroupBy(u => u.Role).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        Assert.Equal(1, roles[UserRole.Admin]);
        Assert.Equal(1, roles[UserRole.Librarian]);
        Assert.Equal(3, roles[UserRole.Reader]);
        Assert.Equal(1, await ctx.Users.CountAsync(u => u.Status == UserStatus.Locked && u.LockReason != null && u.LockedAt != null));
    }

    [Fact]
    public async Task DR_04_Seed_BookCountersMatchTheirCopies()
    {
        var db = await SeededDatabaseAsync();

        await using var ctx = PostgresFixture.NewContext(db);
        var books = await ctx.Books.Include(b => b.Copies).ToListAsync();
        Assert.All(books, b =>
        {
            Assert.True(b.Copies.Count > 0, $"{b.Title} không có bản sao.");
            Assert.Equal(b.Copies.Count, b.TotalCopies);
            Assert.Equal(b.Copies.Count(c => c.Status == LIBERO.Contracts.Books.CopyStatus.Available), b.AvailableCopies);
        });
    }

    [Fact]
    public async Task D_30_Seed_SearchTextEqualsTheNormalizerOutput()
    {
        var db = await SeededDatabaseAsync();

        await using var ctx = PostgresFixture.NewContext(db);
        var books = await ctx.Books.Include(b => b.BookAuthors).ThenInclude(ba => ba.Author).ToListAsync();
        Assert.Equal(12, books.Count);
        Assert.All(books, b =>
        {
            var author = Assert.Single(b.BookAuthors);
            Assert.Equal(1, author.AuthorOrder);
            var expected = TextNormalizer.BuildBookSearchText(b.Title, b.Isbn, author.Author!.AuthorName, b.CallNumber);
            Assert.Equal(expected, b.SearchText);
        });
    }

    [Fact]
    public async Task D_A5_Seed_RunningTwice_ChangesNothing()
    {
        var db = await SeededDatabaseAsync();
        var first = await CountsAsync(db);

        var (exit, _, stderr) = await postgres.RunPsqlAsync(db, Script, onErrorStop: true, AllowSeed);

        Assert.True(exit == 0, stderr);
        Assert.Equal(first, await CountsAsync(db));
    }

    [Fact]
    public async Task D_A5_Seed_RerunDoesNotOverwriteEditedData()
    {
        var db = await SeededDatabaseAsync();
        await using (var ctx = PostgresFixture.NewContext(db))
        {
            await ctx.Database.ExecuteSqlRawAsync("UPDATE users SET full_name = 'Tên đã đổi' WHERE user_code = '22520001'");
        }

        await postgres.RunPsqlAsync(db, Script, onErrorStop: true, AllowSeed);

        await using var after = PostgresFixture.NewContext(db);
        Assert.Equal("Tên đã đổi", (await after.Users.SingleAsync(u => u.UserCode == "22520001")).FullName);
    }

    [Fact]
    public async Task D_A5_Seed_AdminAlreadyBootstrapped_KeepsTheRealAdminAndAddsTheOtherDemoUsers()
    {
        var db = await postgres.CreateScriptDatabaseAsync();
        await using (var ctx = PostgresFixture.NewContext(db))
        {
            await ctx.Database.ExecuteSqlRawAsync(
                "INSERT INTO users(user_code, full_name, email, password_hash, role) VALUES ('AD0001', 'Admin thật', 'that@libero.local', 'x', 'Admin')");
        }

        await postgres.RunPsqlAsync(db, Script, onErrorStop: true, AllowSeed);

        await using var after = PostgresFixture.NewContext(db);
        var admin = await after.Users.SingleAsync(u => u.UserCode == "AD0001");
        Assert.Equal("that@libero.local", admin.Email); // không bị ghi đè bằng Admin demo
        Assert.Equal(5, await after.Users.CountAsync());
    }

    // ---------- Đăng nhập bằng API thật với tài khoản demo ----------

    [Theory]
    [InlineData("admin@gmail.com", UserRole.Admin)]
    [InlineData("libarian@gmail.com", UserRole.Librarian)]
    [InlineData("user@gmail.com", UserRole.Reader)]
    [InlineData("reader2@gmail.com", UserRole.Reader)]
    [InlineData("AD0001", UserRole.Admin)]
    [InlineData("NV0007", UserRole.Librarian)]
    [InlineData("22520001", UserRole.Reader)]
    public async Task D_A5_DemoAccounts_CanLogInWithTheDemoPassword(string identifier, UserRole role)
    {
        var db = await SeededDatabaseAsync();
        await using var factory = new PostgresApiFactory(db);

        var response = await factory.CreateClient().PostAsJsonAsync("/api/auth/login",
            new LoginRequest { Identifier = identifier, Password = DemoPassword }, Web);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(role, (await response.Content.ReadFromJsonAsync<LoginResponse>(Web))!.Role);
    }

    [Fact]
    public async Task BR_29_DemoLockedAccount_Gets403AccountLocked_WithTheRightPassword()
    {
        var db = await SeededDatabaseAsync();
        await using var factory = new PostgresApiFactory(db);

        var response = await factory.CreateClient().PostAsJsonAsync("/api/auth/login",
            new LoginRequest { Identifier = "locked@gmail.com", Password = DemoPassword }, Web);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(ApiErrorCodes.AccountLocked, (await response.Content.ReadFromJsonAsync<ApiError>(Web))!.Code);
    }

    [Fact]
    public async Task D_A5_DemoAccount_WrongPassword_Gets401()
    {
        var db = await SeededDatabaseAsync();
        await using var factory = new PostgresApiFactory(db);

        var response = await factory.CreateClient().PostAsJsonAsync("/api/auth/login",
            new LoginRequest { Identifier = "user@gmail.com", Password = "sai-mat-khau" }, Web);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task FR_CAT_01_Seed_ReaderCanFindBooksByAccentFreeSearch_AndMeReturnsTheProfile()
    {
        var db = await SeededDatabaseAsync();
        await using var factory = new PostgresApiFactory(db);
        var client = factory.CreateClient();
        var login = await (await client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest { Identifier = "user@gmail.com", Password = DemoPassword }, Web)).Content.ReadFromJsonAsync<LoginResponse>(Web);
        client.DefaultRequestHeaders.Authorization = new("Bearer", login!.AccessToken);

        var search = await client.GetAsync("/api/books/search?query=dai%20cuong%20van%20hoa");
        var me = await client.GetFromJsonAsync<UserDto>("/api/me", Web);

        Assert.Equal(HttpStatusCode.OK, search.StatusCode);
        var page = await search.Content.ReadFromJsonAsync<PagedResult<BookSummaryDto>>(Web);
        Assert.Contains(page!.Items, b => b.Title == "Đại cương văn hóa Việt Nam");
        Assert.Equal("22520001", me!.UserCode);
        Assert.Equal("Lê Minh Anh", me.FullName);
        Assert.Equal("user@gmail.com", me.Email);
    }

    // ---------- Hỗ trợ ----------

    private async Task<string> SeededDatabaseAsync()
    {
        var db = await postgres.CreateScriptDatabaseAsync();
        var (exit, stdout, stderr) = await postgres.RunPsqlAsync(db, Script, onErrorStop: true, AllowSeed);
        Assert.True(exit == 0, $"psql thất bại ({exit}): {stderr}\n{stdout}");
        return db;
    }

    private static async Task<(int Categories, int Users, int Books, int Copies, int BookAuthors)> CountsAsync(string connectionString)
    {
        await using var ctx = PostgresFixture.NewContext(connectionString);
        return (
            await ctx.Categories.CountAsync(),
            await ctx.Users.CountAsync(),
            await ctx.Books.CountAsync(),
            await ctx.BookCopies.CountAsync(),
            await ctx.Set<LIBERO.Api.Data.Entities.BookAuthor>().CountAsync());
    }
}
