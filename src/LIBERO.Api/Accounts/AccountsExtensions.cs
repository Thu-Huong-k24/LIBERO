using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LIBERO.Api.Accounts;

public static class AccountsExtensions
{
    /// <summary>
    /// Tính năng tài khoản (BE-101…BE-105, BE-007): đăng nhập, đăng ký, hồ sơ, quản trị người dùng, bootstrap Admin.
    /// Hạ tầng xác thực (JWT, policy, người dùng hiện tại) đăng ký riêng ở <c>AddLiberoSecurity</c>.
    /// </summary>
    public static IServiceCollection AddLiberoAccounts(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<ILoginService, LoginService>();
        services.AddScoped<IProfileService, ProfileService>();
        services.AddScoped<IUserCodeGenerator, UserCodeGenerator>();
        services.AddScoped<IRegisterService, RegisterService>();
        services.AddScoped<IForgotPasswordService, ForgotPasswordService>();
        services.AddScoped<IAdminUserService, AdminUserService>();
        services.AddScoped<AdminBootstrapper>();
        return services;
    }
}
