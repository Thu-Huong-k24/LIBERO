using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LIBERO.Api.Jobs;
using LIBERO.Contracts.Common;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using LIBERO.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace LIBERO.Api.Tests;

/// <summary>BE-001 / NFR-13: skeleton LIBERO.Api dựng được và các gói D-A2 chạy trên net10.0.</summary>
public class SkeletonTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public SkeletonTests(ApiFactory factory) => _factory = factory;

    [Fact]
    public async Task BE_001_NFR_13_Health_ReturnsOk_WithContractVersion()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("ok", body.GetProperty("status").GetString());
        Assert.Equal(ContractVersion.Current, body.GetProperty("contractVersion").GetString());
    }

    [Fact]
    public void BE_001_NFR_13_ContractsVersion_Is_2_3_0()
    {
        Assert.Equal("2.3.0", ContractVersion.Current);
    }

    [Fact]
    public void CR_39_ApiFactory_DisablesBackgroundCirculationJobs()
    {
        Assert.False(_factory.Services.GetRequiredService<IOptions<CirculationJobsOptions>>().Value.Enabled);
    }

    [Fact]
    public void BE_001_NFR_13_Api_Targets_Net10_And_DoesNotReference_Wpf()
    {
        var api = typeof(Program).Assembly;

        Assert.Equal(10, Environment.Version.Major);
        Assert.DoesNotContain(api.GetReferencedAssemblies(), a => a.Name == "LIBERO" || a.Name!.StartsWith("PresentationFramework"));
        // ContractVersion.Current là const nên bị inline; kiểm tra Contracts được kéo theo vào output qua ProjectReference.
        Assert.True(File.Exists(Path.Combine(AppContext.BaseDirectory, "LIBERO.Contracts.dll")));
    }

    [Fact]
    public void BE_001_D_A2_BCrypt_HashAndVerify_Works()
    {
        var hash = BCrypt.Net.BCrypt.HashPassword("Pa55word!", workFactor: 4);

        Assert.True(BCrypt.Net.BCrypt.Verify("Pa55word!", hash));
        Assert.False(BCrypt.Net.BCrypt.Verify("sai-mat-khau", hash));
    }

    [Fact]
    public void BE_001_D_A2_Npgsql_EfCore_BuildsOptions_WithoutConnecting()
    {
        var options = new DbContextOptionsBuilder<DbContext>()
            .UseNpgsql("Host=localhost;Port=5433;Database=libero;Username=u;Password=p")
            .Options;

        using var ctx = new DbContext(options);

        Assert.Equal("Npgsql.EntityFrameworkCore.PostgreSQL", ctx.Database.ProviderName);
    }

    [Fact]
    public void BE_001_D_A2_JwtBearer_Package_IsLoadable()
    {
        Assert.Equal("Bearer", JwtBearerDefaults.AuthenticationScheme);
        Assert.NotNull(typeof(JwtBearerHandler));
    }
}
