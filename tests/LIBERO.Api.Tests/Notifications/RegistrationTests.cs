using LIBERO.Api.Auditing;
using LIBERO.Api.Notifications;
using LIBERO.Api.Tests.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LIBERO.Api.Tests.Notifications;

/// <summary>Ba dịch vụ dùng chung (BE-006, BE-008) đã được đăng ký trong host thật của API, để story khác chỉ việc inject.</summary>
public sealed class RegistrationTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public RegistrationTests(ApiFactory factory) => _factory = factory;

    [Fact]
    public void BE_006_BE_008_Services_AreResolvableFromTheApiHost()
    {
        var factory = _factory.WithWebHostBuilder(b => b.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(
            new Dictionary<string, string?> { ["ConnectionStrings:Default"] = "Host=localhost;Database=unused;Username=u;Password=p" })));
        using var scope = factory.Services.CreateScope();

        Assert.IsType<AuditLogWriter>(scope.ServiceProvider.GetRequiredService<IAuditLogWriter>());
        Assert.IsType<NotificationService>(scope.ServiceProvider.GetRequiredService<INotificationService>());
        Assert.IsType<OutboxEmailSender>(scope.ServiceProvider.GetRequiredService<IEmailSender>()); // D-29, BE-009
        Assert.IsType<MailKitSmtpMailer>(scope.ServiceProvider.GetRequiredService<ISmtpMailer>());
        Assert.IsType<DbSmtpSettingsProvider>(scope.ServiceProvider.GetRequiredService<ISmtpSettingsProvider>());
        Assert.IsType<EmailOutboxDispatcher>(scope.ServiceProvider.GetRequiredService<EmailOutboxDispatcher>());
    }

    [Fact]
    public void BE_006_BE_008_Services_ShareOneDbContextPerRequest_SoTheyJoinTheBusinessTransaction()
    {
        var factory = _factory.WithWebHostBuilder(b => b.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(
            new Dictionary<string, string?> { ["ConnectionStrings:Default"] = "Host=localhost;Database=unused;Username=u;Password=p" })));
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LIBERO.Api.Data.LiberoDbContext>();

        // Cùng một DbContext trong một scope: log và thông báo nằm trong giao dịch của service nghiệp vụ dùng DbContext đó.
        Assert.Same(db, scope.ServiceProvider.GetRequiredService<LIBERO.Api.Data.LiberoDbContext>());
        var audit = scope.ServiceProvider.GetRequiredService<IAuditLogWriter>();
        audit.Add(new AuditEntry(AuditActions.ReportExported));
        Assert.Single(db.ChangeTracker.Entries<LIBERO.Api.Data.Entities.AuditLog>());
    }
}
