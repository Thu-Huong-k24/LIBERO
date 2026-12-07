using LIBERO.Contracts.Users;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace LIBERO.Api.Auth;

public static class AuthExtensions
{
    /// <summary>
    /// JWT Bearer HS256 + policy theo vai trò (BE-003 phần 1). Cấu hình đọc lười từ <see cref="JwtOptions"/>
    /// nên secret có thể đến từ user-secrets/biến môi trường/test. Thiếu hoặc sai cấu hình → ứng dụng không khởi động.
    /// </summary>
    public static IServiceCollection AddLiberoAuth(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IValidateOptions<JwtOptions>, JwtOptionsValidator>();
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateOnStart();

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IJwtTokenService, JwtTokenService>();
        // D-27: kiểm UserStatus mỗi request đã xác thực. Test thay bản này để không cần DB.
        services.TryAddScoped<IAccountStatusReader, DbAccountStatusReader>();
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();
        services.AddScoped<ILoginService, LoginService>();
        services.AddScoped<IProfileService, ProfileService>();
        services.AddScoped<IUserCodeGenerator, UserCodeGenerator>();
        services.AddScoped<IRegisterService, RegisterService>();
        services.AddScoped<IAdminUserService, AdminUserService>();
        services.AddScoped<AdminBootstrapper>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwtOptions) =>
            {
                var jwt = jwtOptions.Value;

                // Giữ nguyên tên claim "sub"/"role"/"jti", không đổi sang ClaimTypes.* của .NET.
                bearer.MapInboundClaims = false;
                bearer.RequireHttpsMetadata = false; // không dùng metadata/OIDC; HTTPS do hạ tầng (BE-401)
                bearer.Events = AccountStatusGuard.CreateEvents();
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateLifetime = true,
                    RequireExpirationTime = true,
                    RequireSignedTokens = true,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(jwt.KeyBytes),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ClockSkew = TimeSpan.FromSeconds(jwt.ClockSkewSeconds),
                    NameClaimType = LiberoClaims.Subject,
                    RoleClaimType = LiberoClaims.Role
                };
            });

        services.AddAuthorizationBuilder()
            // Mặc định mọi endpoint cần JWT (BR-41); endpoint công khai phải ghi rõ [AllowAnonymous].
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(Policies.ReaderOnly, p => p.RequireRole(Policies.Roles(UserRole.Reader)))
            .AddPolicy(Policies.LibrarianOnly, p => p.RequireRole(Policies.Roles(UserRole.Librarian)))
            .AddPolicy(Policies.AdminOnly, p => p.RequireRole(Policies.Roles(UserRole.Admin)))
            .AddPolicy(Policies.ReaderOrLibrarian, p => p.RequireRole(Policies.Roles(UserRole.Reader, UserRole.Librarian)))
            .AddPolicy(Policies.LibrarianOrAdmin, p => p.RequireRole(Policies.Roles(UserRole.Librarian, UserRole.Admin)))
            .AddPolicy(Policies.AnyRole, p => p.RequireRole(Policies.Roles(UserRole.Reader, UserRole.Librarian, UserRole.Admin)));

        return services;
    }
}
