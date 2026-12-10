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
        foreach (var forbidden in new[] { "LIBERO.Api.Data", "LIBERO.Api.Persistence", "LIBERO.Api.Reservations", "LIBERO.Api.Loans", "LIBERO.Api.Security", "LIBERO.Api.Accounts", "LIBERO.Api.Auditing", "LIBERO.Api.Notifications", "LIBERO.Api.Catalog" })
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

    // ===== Refactor coupling/cohesion: luật cho các module mới tách (Security, Accounts, Admin, Catalog, Jobs) =====

    private static string? TopModule(string? ns)
        => ns is not null && ns.StartsWith("LIBERO.Api.", StringComparison.Ordinal) ? ns.Split('.')[2] : null;

    private static IEnumerable<string> ViolationsUnder(string fromModule, string forbiddenModule)
        => Api.GetTypes()
            .Where(t => TopModule(t.Namespace) == fromModule && !t.Name.StartsWith('<'))
            .SelectMany(t => DependenciesOf(t).Where(d => TopModule(d.Namespace) == forbiddenModule).Select(d => $"{t.FullName} → {d.FullName}"));

    [Fact]
    public void NFR_13_TopLevelModules_HaveNoDependencyCycles()
    {
        var graph = Api.GetTypes()
            .Where(t => TopModule(t.Namespace) is not null && !t.Name.StartsWith('<'))
            .GroupBy(t => TopModule(t.Namespace)!)
            .ToDictionary(
                g => g.Key,
                g => g.SelectMany(DependenciesOf).Select(d => TopModule(d.Namespace)).OfType<string>().Where(m => m != g.Key).ToHashSet());

        var cycles = new List<string>();
        foreach (var start in graph.Keys)
        {
            var stack = new Stack<(string Node, List<string> Path)>();
            stack.Push((start, [start]));
            while (stack.Count > 0)
            {
                var (node, path) = stack.Pop();
                foreach (var next in graph.GetValueOrDefault(node) ?? [])
                {
                    if (next == start)
                        cycles.Add(string.Join(" → ", path.Append(start)));
                    else if (!path.Contains(next))
                        stack.Push((next, [.. path, next]));
                }
            }
        }

        Assert.Empty(cycles.Distinct());
    }

    [Theory]
    [InlineData("Accounts")]
    [InlineData("Admin")]
    [InlineData("Auditing")]
    [InlineData("Catalog")]
    [InlineData("Jobs")]
    [InlineData("Loans")]
    [InlineData("Notifications")]
    [InlineData("Reservations")]
    public void NFR_13_Security_IsInfrastructure_DoesNotDependOnFeatureModules(string feature)
        => Assert.Empty(ViolationsUnder("Security", feature));

    [Theory]
    [InlineData("Data")]
    [InlineData("Persistence")]
    [InlineData("Notifications")]
    public void NFR_13_Jobs_OnlySchedules_DoesNotTouchDataDirectly(string forbidden)
        => Assert.Empty(ViolationsUnder("Jobs", forbidden));

    [Theory]
    [InlineData("Catalog", "Loans")]
    [InlineData("Catalog", "Reservations")]
    [InlineData("Admin", "Loans")]
    [InlineData("Admin", "Reservations")]
    [InlineData("Accounts", "Loans")]
    [InlineData("Accounts", "Reservations")]
    [InlineData("Accounts", "Admin")]
    [InlineData("Admin", "Accounts")]
    public void NFR_13_NonCirculationModules_StayIndependent(string from, string forbidden)
        => Assert.Empty(ViolationsUnder(from, forbidden));

    [Theory]
    [InlineData("LIBERO.Api.Catalog")]
    [InlineData("LIBERO.Api.Admin")]
    [InlineData("LIBERO.Api.Accounts")]
    [InlineData("LIBERO.Api.Jobs")]
    public void NFR_13_OtherModules_DependOnAuditAndNotificationInterfacesOnly(string ns)
    {
        var implementations = new[] { typeof(AuditLogWriter), typeof(NotificationService), typeof(LoggingEmailSender), typeof(OutboxEmailSender) };
        Assert.Empty(TypesIn(ns).SelectMany(DependenciesOf).Intersect(implementations));
    }
}
