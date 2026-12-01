using System.Reflection;
using NetArchTest.Rules;

namespace RequestsSystem.Architecture.Tests;

/// <summary>
/// CLAUDE.md: Api -> Core and Infrastructure; Infrastructure -> Core;
/// Core references neither and does not use EF Core.
/// Controllers handle HTTP only: no DbContext or EF Core queries.
/// </summary>
public sealed class DependencyRulesTests
{
    private static readonly Assembly CoreAssembly = Assembly.Load("Core");
    private static readonly Assembly InfrastructureAssembly = Assembly.Load("Infrastructure");
    private static readonly Assembly ApiAssembly = Assembly.Load("Api");

    [Fact]
    public void Core_does_not_reference_other_projects_or_data_access()
    {
        string[] forbidden =
        [
            "Api",
            "Infrastructure",
            "Microsoft.EntityFrameworkCore",
            "Npgsql",
            "Microsoft.AspNetCore",
        ];

        var referenced = CoreAssembly.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty);
        Assert.DoesNotContain(referenced, name => forbidden.Any(f => name == f || name.StartsWith(f + ".", StringComparison.Ordinal)));

        var result = Types.InAssembly(CoreAssembly)
            .Should()
            .NotHaveDependencyOnAny(
                "RequestsSystem.Api",
                "RequestsSystem.Infrastructure",
                "Microsoft.EntityFrameworkCore",
                "Npgsql",
                "Microsoft.AspNetCore")
            .GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    [Fact]
    public void Infrastructure_does_not_reference_Api()
    {
        Assert.DoesNotContain(InfrastructureAssembly.GetReferencedAssemblies(), a => a.Name == "Api");

        var result = Types.InAssembly(InfrastructureAssembly)
            .Should()
            .NotHaveDependencyOn("RequestsSystem.Api")
            .GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    [Fact]
    public void Controllers_do_not_use_EF_Core_or_persistence_types()
    {
        var result = Types.InAssembly(ApiAssembly)
            .That()
            .ResideInNamespace("RequestsSystem.Api.Controllers")
            .Should()
            .NotHaveDependencyOnAny(
                "Microsoft.EntityFrameworkCore",
                "Npgsql",
                "RequestsSystem.Infrastructure")
            .GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    private static string Describe(NetArchTest.Rules.TestResult result) =>
        result.IsSuccessful
            ? string.Empty
            : "Violations: " + string.Join(", ", result.FailingTypeNames ?? []);
}
