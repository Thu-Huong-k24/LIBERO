using System.Reflection;
using LIBERO.Api.Auditing;
using LIBERO.Api.Domain;
using LIBERO.Api.Loans;
using LIBERO.Api.Notifications;
using LIBERO.Api.Persistence;
using LIBERO.Api.Reservations;
using Xunit;

namespace LIBERO.Api.Tests;

/// <summary>
/// NFR-13 và quyết định D-28…: các quy tắc phụ thuộc giữa các thành phần của LIBERO.Api, kiểm bằng reflection để
/// một lần "tiện tay" using nhầm không âm thầm làm rối kiến trúc.
/// </summary>
public class ArchitectureTests
{
    private static readonly Assembly Api = typeof(ReservationService).Assembly;

    /// <summary>Mọi kiểu mà <paramref name="type"/> nhắc tới qua trường, thuộc tính, phương thức, tham số, kiểu cơ sở, interface.</summary>
    private static IEnumerable<Type> DependenciesOf(Type type)
    {
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        var seen = new List<Type?> { type.BaseType };
        seen.AddRange(type.GetInterfaces());
        foreach (var f in type.GetFields(all)) seen.Add(f.FieldType);
        foreach (var p in type.GetProperties(all)) seen.Add(p.PropertyType);
        foreach (var c in type.GetConstructors(all)) seen.AddRange(c.GetParameters().Select(x => x.ParameterType));
        foreach (var m in type.GetMethods(all))
        {
            seen.Add(m.ReturnType);
            seen.AddRange(m.GetParameters().Select(x => x.ParameterType));
        }

        return seen.Where(t => t is not null).SelectMany(t => Flatten(t!)).Distinct();
    }

    private static IEnumerable<Type> Flatten(Type t)
    {
        yield return t;
        if (t.HasElementType) foreach (var e in Flatten(t.GetElementType()!)) yield return e;
        if (t.IsGenericType) foreach (var a in t.GetGenericArguments().SelectMany(Flatten)) yield return a;
    }

    private static IEnumerable<Type> TypesIn(string ns) =>
        Api.GetTypes().Where(t => t.Namespace == ns && !t.Name.StartsWith('<'));

    private static IEnumerable<string> Violations(string fromNamespace, string forbiddenNamespace)
        => TypesIn(fromNamespace)
            .SelectMany(t => DependenciesOf(t).Where(d => d.Namespace == forbiddenNamespace).Select(d => $"{t.Name} → {d.Name}"));

    [Fact]
    public void NFR_13_Loans_DoesNotDependOn_Reservations()
        => Assert.Empty(Violations("LIBERO.Api.Loans", "LIBERO.Api.Reservations"));

    [Fact]
    public void NFR_13_Reservations_DoesNotDependOn_Loans()
        => Assert.Empty(Violations("LIBERO.Api.Reservations", "LIBERO.Api.Loans"));

    [Fact]
    public void NFR_13_Domain_IsPure_NoDependencyOnDataAccessOrFeatureFolders()
    {
        foreach (var forbidden in new[] { "LIBERO.Api.Data", "LIBERO.Api.Persistence", "LIBERO.Api.Reservations", "LIBERO.Api.Loans", "LIBERO.Api.Auth", "LIBERO.Api.Auditing", "LIBERO.Api.Notifications", "LIBERO.Api.Catalog" })
            Assert.Empty(Violations("LIBERO.Api.Domain", forbidden));
        Assert.DoesNotContain(TypesIn("LIBERO.Api.Domain").SelectMany(DependenciesOf),
            t => t.Namespace?.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal) == true);
    }

    [Fact]
    public void NFR_13_Api_DoesNotReferenceWpfOrClientAssemblies()
    {
        var referenced = Api.GetReferencedAssemblies().Select(a => a.Name).ToList();
        Assert.DoesNotContain(referenced, n => n is not null && (n.StartsWith("PresentationFramework", StringComparison.Ordinal)
            || n.StartsWith("WindowsBase", StringComparison.Ordinal) || n == "LIBERO"));
    }

    [Fact]
    public void BR_38_EveryCirculationRepository_SharesTheSameUnitOfWorkContract()
    {
        Assert.True(typeof(IUnitOfWork).IsAssignableFrom(typeof(IReservationRepository)));
        Assert.True(typeof(IUnitOfWork).IsAssignableFrom(typeof(ILoanRepository)));
        // Không khai báo lại InTransactionAsync/SaveChangesAsync: chỉ có một định nghĩa trong IUnitOfWork.
        foreach (var repo in new[] { typeof(IReservationRepository), typeof(ILoanRepository) })
        {
            Assert.DoesNotContain(repo.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly),
                m => m.Name is "InTransactionAsync" or "SaveChangesAsync");
        }
    }

    [Fact]
    public void BR_38_SharedRecords_LiveInPersistence_NotInAFeatureFolder()
    {
        foreach (var record in new[] { typeof(ReaderRecord), typeof(BookRecord), typeof(CopyRecord), typeof(ReservationRecord) })
            Assert.Equal("LIBERO.Api.Persistence", record.Namespace);
    }

    [Fact]
    public void BE_302_LoanRecord_StaysWithItsFeature()
        => Assert.Equal("LIBERO.Api.Loans", typeof(LoanRecord).Namespace);

    [Fact]
    public void NFR_13_Auditing_AndNotifications_AreIndependentOfBusinessModulesAndOfEachOther()
    {
        foreach (var forbidden in new[] { "LIBERO.Api.Reservations", "LIBERO.Api.Loans" })
        {
            Assert.Empty(Violations("LIBERO.Api.Auditing", forbidden));
            Assert.Empty(Violations("LIBERO.Api.Notifications", forbidden));
        }

        Assert.Empty(Violations("LIBERO.Api.Auditing", "LIBERO.Api.Notifications"));
        Assert.Empty(Violations("LIBERO.Api.Notifications", "LIBERO.Api.Auditing"));
    }

    [Fact]
    public void NFR_13_BusinessModules_DependOnAuditAndNotificationInterfacesOnly_NotImplementations()
    {
        var implementations = new[] { typeof(AuditLogWriter), typeof(NotificationService), typeof(LoggingEmailSender), typeof(OutboxEmailSender) };
        foreach (var ns in new[] { "LIBERO.Api.Reservations", "LIBERO.Api.Loans" })
        {
            var dependencies = TypesIn(ns).SelectMany(DependenciesOf).ToList();
            Assert.Empty(dependencies.Intersect(implementations));
        }
    }
}
