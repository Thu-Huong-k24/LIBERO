using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Persistence;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Common;
using Xunit;

namespace LIBERO.Api.Tests.Admin;

/// <summary>
/// BE-110: kiểm thử tích hợp cho <c>GET /api/public/opening-hours</c> (#49, FR-AUTH-08, BR-37, D-13).
/// </summary>
[Collection(PostgresFixture.CollectionName)]
public class PublicOpeningHoursEndpointTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private string _connectionString = null!;
    private PostgresApiFactory _factory = null!;

    public async Task InitializeAsync()
    {
        _connectionString = await postgres.CreateMigratedDatabaseAsync();
        _factory = new PostgresApiFactory(_connectionString);
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task BE_110_BR_37_OpeningHours_WithoutToken_ReturnsDefaultsWhenUnseeded_AndReflectsDatabaseConfig()
    {
        var client = _factory.CreateClient().Anonymous();

        // 1. Khi bảng system_configs chưa có OpenTime/CloseTime → trả mặc định BR-37 (07:30–20:00, Thứ 2–Thứ 7).
        var defaultsResp = await client.GetAsync("/api/public/opening-hours");
        Assert.Equal(HttpStatusCode.OK, defaultsResp.StatusCode);
        var defaults = await defaultsResp.Content.ReadFromJsonAsync<LibraryHoursDto>(Web);
        Assert.NotNull(defaults);
        Assert.Equal(new TimeOnly(7, 30), defaults!.OpenTime);
        Assert.Equal(new TimeOnly(20, 0), defaults.CloseTime);
        Assert.Equal([1, 2, 3, 4, 5, 6], defaults.OpenIsoWeekdays);

        // 2. Khi system_configs có OpenTime/CloseTime → endpoint trả đúng giá trị mới.
        await using (var db = PostgresFixture.NewContext(_connectionString))
        {
            db.SystemConfigs.AddRange(
                new SystemConfig { ConfigKey = SystemConfigKeys.OpenTime, ConfigValue = "\"08:00\"", UpdatedAt = DateTimeOffset.UtcNow },
                new SystemConfig { ConfigKey = SystemConfigKeys.CloseTime, ConfigValue = "\"21:30\"", UpdatedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
        }

        var updated = await client.GetFromJsonAsync<LibraryHoursDto>("/api/public/opening-hours", Web);
        Assert.NotNull(updated);
        Assert.Equal(new TimeOnly(8, 0), updated!.OpenTime);
        Assert.Equal(new TimeOnly(21, 30), updated.CloseTime);
        Assert.Equal([1, 2, 3, 4, 5, 6], updated.OpenIsoWeekdays);
    }
}

