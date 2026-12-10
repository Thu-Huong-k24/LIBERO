using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using LIBERO.Api.Security;
using LIBERO.Api.Middleware;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Users;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace LIBERO.Api.Tests;

/// <summary>Các lỗi nhỏ tìm thấy khi review BE-004/BE-003 (L1, L3, L4, L5): test tái hiện trước, rồi mới sửa.</summary>
public class ReviewFixTests
{
    // ---- L1: middleware lỗi không xóa header đã đặt trước đó (vd. CORS ở BE-401) ----

    [Fact]
    public async Task BE_004_BR_44_ExceptionMiddleware_KeepsHeadersSetBeforeTheError()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.ConfigureHttpJsonOptions(o => ApiJson.Apply(o.SerializerOptions));
        var context = new DefaultHttpContext { RequestServices = services.BuildServiceProvider() };
        context.Response.Body = new MemoryStream();

        var middleware = new ExceptionHandlingMiddleware(
            next: ctx =>
            {
                ctx.Response.Headers["Access-Control-Allow-Origin"] = "https://app.example";
                ctx.Response.ContentLength = 5; // mô tả thân cũ, không được giữ lại
                throw ApiException.Conflict("CONCURRENCY_CONFLICT", "Xung đột.");
            },
            logger: NullLogger<ExceptionHandlingMiddleware>.Instance);

        await middleware.InvokeAsync(context);

        Assert.Equal(409, context.Response.StatusCode);
        Assert.Equal("https://app.example", context.Response.Headers["Access-Control-Allow-Origin"].ToString());
        context.Response.Body.Position = 0;
        var body = await JsonSerializer.DeserializeAsync<JsonElement>(context.Response.Body);
        Assert.Equal("CONCURRENCY_CONFLICT", body.GetProperty("code").GetString());
    }

    // ---- L3: thông báo tiếng Việt cho Compare/Phone/Url ----

    [Theory]
    [InlineData(typeof(CompareAttribute), "Trường {0} không khớp với trường {1}.")]
    [InlineData(typeof(PhoneAttribute), "Trường {0} không phải số điện thoại hợp lệ.")]
    [InlineData(typeof(UrlAttribute), "Trường {0} không phải đường dẫn hợp lệ.")]
    public void BR_45_ValidationMessages_CoverCompareAndPhoneAndUrl(Type attributeType, string expected)
    {
        ValidationAttribute attribute = attributeType == typeof(CompareAttribute)
            ? new CompareAttribute("Other")
            : (ValidationAttribute)Activator.CreateInstance(attributeType)!;
        var identity = ModelMetadataIdentity.ForType(typeof(string));
        var context = new ValidationMetadataProviderContext(identity, ModelAttributes.GetAttributesForType(typeof(string)));
        context.ValidationMetadata.ValidatorMetadata.Add(attribute);

        new VietnameseValidationMetadataProvider().CreateValidationMetadata(context);

        Assert.Equal(expected, attribute.ErrorMessage);
    }

    // ---- L4: không trả nguyên văn thông báo của ngoại lệ không phải JSON cho client ----

    [Fact]
    public void BR_45_ModelState_UnknownException_DoesNotLeakInternalMessage()
    {
        var modelState = new ModelStateDictionary();
        var metadata = new EmptyModelMetadataProvider().GetMetadataForType(typeof(string));
        modelState.AddModelError("Email", new InvalidOperationException("chi tiết nội bộ: LIBERO.Internal.Secret"), metadata);
        var actionContext = new ActionContext(
            new DefaultHttpContext(), new Microsoft.AspNetCore.Routing.RouteData(),
            new ActionDescriptor { Parameters = [] }, modelState);

        var result = (BadRequestObjectResult)ModelStateErrorFactory.Create(actionContext);

        var error = Assert.IsType<ApiError>(result.Value);
        var messages = Assert.Single(error.FieldErrors!, p => p.Key == "Email").Value;
        Assert.DoesNotContain(messages, m => m.Contains("Secret") || m.Contains("nội bộ"));
        Assert.Equal(ApiMessages.InvalidValue, Assert.Single(messages));
    }

    // ---- L5: token vẫn đúng khi cache khóa ký; hai token liên tiếp có jti khác nhau ----

    [Fact]
    public void BE_003_JwtTokenService_ReusesSigningKey_ButIssuesUniqueTokens()
    {
        var options = Options.Create(new JwtOptions { Key = new string('k', 64) });
        var service = new JwtTokenService(options, TimeProvider.System);

        var first = service.CreateAccessToken(7, UserRole.Reader);
        var second = service.CreateAccessToken(7, UserRole.Reader);

        Assert.NotEqual(first.TokenId, second.TokenId);
        Assert.NotEqual(first.Token, second.Token);
        Assert.Equal(3, first.Token.Split('.').Length);
    }
}
