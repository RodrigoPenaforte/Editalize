using System.Reflection;
using Editalize.Modules.Audit.Infrastructure;
using Editalize.Modules.Concursos.Infrastructure;
using Editalize.Modules.Documents.Infrastructure;
using Editalize.Modules.Flashcards.Infrastructure;
using Editalize.Modules.Identity.Infrastructure;
using Editalize.Modules.Subscription.Infrastructure;
using NetArchTest.Rules;

namespace Editalize.Architecture.Tests;

public class ModuleBoundaryTests
{
    private static readonly Assembly[] AllModules =
    [
        typeof(IdentityModule).Assembly,
        typeof(ConcursosModule).Assembly,
        typeof(DocumentsModule).Assembly,
        typeof(FlashcardsModule).Assembly,
        typeof(SubscriptionModule).Assembly,
        typeof(AuditModule).Assembly
    ];

    public static IEnumerable<object[]> Modules()
    {
        foreach (var assembly in AllModules)
        {
            yield return [assembly];
        }
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Domain_and_application_do_not_reference_entity_framework(Assembly assembly)
    {
        var result = Types.InAssembly(assembly)
            .That()
            .ResideInNamespaceMatching(@"\.(Domain|Application)(\.|$)")
            .ShouldNot()
            .HaveDependencyOn("Microsoft.EntityFrameworkCore")
            .GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Module_does_not_reference_another_module(Assembly assembly)
    {
        var others = AllModules
            .Where(candidate => candidate != assembly)
            .Select(candidate => candidate.GetName().Name!)
            .ToArray();

        var result = Types.InAssembly(assembly)
            .ShouldNot()
            .HaveDependencyOnAny(others)
            .GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    private static string Describe(TestResult result)
    {
        return string.Join(", ", result.FailingTypes ?? []);
    }
}
