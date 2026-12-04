using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Users;
using Xunit;

namespace LIBERO.Api.Tests;

/// <summary>BE-005: kiểm chính các helper của harness để test tranh chấp về sau tin cậy được vào chúng.</summary>
public class HarnessTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task BE_005_RunTogether_ActionsReallyOverlap()
    {
        // Mỗi thao tác chờ tất cả cùng đến một Barrier; chỉ khi chạy đồng thời mới không quá hạn.
        using var barrier = new Barrier(3);

        var results = await Concurrent.RunTogetherAsync(
            () => Task.Run(() => barrier.SignalAndWait(TimeSpan.FromSeconds(5))),
            () => Task.Run(() => barrier.SignalAndWait(TimeSpan.FromSeconds(5))),
            () => Task.Run(() => barrier.SignalAndWait(TimeSpan.FromSeconds(5))));

        Assert.All(results, Assert.True);
    }

    [Fact]
    public async Task BE_005_RunTogether_ReturnsResultsInTheOrderOfTheActions()
    {
        var results = await Concurrent.RunTogetherAsync(
            async () => { await Task.Delay(60); return "chậm"; },
            () => Task.FromResult("nhanh"));

        Assert.Equal(["chậm", "nhanh"], results);
    }

    [Fact]
    public async Task BE_005_RunTogether_WhenOneActionThrows_OthersStillFinish_ThenItRethrows()
    {
        var otherFinished = false;

        await Assert.ThrowsAsync<InvalidOperationException>(() => Concurrent.RunTogetherAsync<int>(
            () => throw new InvalidOperationException("lỗi giả"),
            async () => { await Task.Delay(50); otherFinished = true; return 1; }));

        Assert.True(otherFinished);
    }

    [Fact]
    public async Task BE_005_RunTogether_NeedsAtLeastTwoActions()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Concurrent.RunTogetherAsync(() => Task.FromResult(1)));
    }

    [Theory]
    [InlineData(UserRole.Reader, 7)]
    [InlineData(UserRole.Librarian, 8)]
    [InlineData(UserRole.Admin, 9)]
    public async Task BE_005_AsRole_SendsTokenOfThatRoleAndUser(UserRole role, int userId)
    {
        var response = await factory.CreateClient().AsRole(role, userId).GetAsync("/_test/auth/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var me = await response.Content.ReadFromJsonAsync<JsonElement>(Web);
        Assert.Equal(userId, me.GetProperty("userId").GetInt32());
        Assert.Equal(role.ToString(), me.GetProperty("role").GetString());
    }

    [Fact]
    public async Task BE_005_AsRole_ThenAnonymous_RemovesTheToken()
    {
        var client = factory.CreateClient().AsRole(UserRole.Admin);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/_test/auth/admin")).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.Anonymous().GetAsync("/_test/auth/admin")).StatusCode);
    }
}
