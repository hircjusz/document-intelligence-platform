using System.Reflection;
using NetArchTest.Rules;

namespace DocumentIntelligence.ArchitectureTests;

/// <summary>
/// Checks compiled types: no type in a layer may use a type from a layer it must not depend on.
/// </summary>
public sealed class TypeDependencyTests
{
    [Fact]
    public void Domain_depends_on_no_other_layer() =>
        AssertNoDependency(
            Layers.DomainAssembly,
            Layers.Application, Layers.Infrastructure, Layers.Api, Layers.WorkerOcr);

    [Fact]
    public void Application_depends_only_on_domain() =>
        AssertNoDependency(
            Layers.ApplicationAssembly,
            Layers.Infrastructure, Layers.Api, Layers.WorkerOcr);

    [Fact]
    public void Infrastructure_does_not_depend_on_hosts() =>
        AssertNoDependency(
            Layers.InfrastructureAssembly,
            Layers.Api, Layers.WorkerOcr);

    [Fact]
    public void Api_does_not_depend_on_workers() =>
        AssertNoDependency(Layers.ApiAssembly, Layers.WorkerOcr);

    [Fact]
    public void Worker_does_not_depend_on_api() =>
        AssertNoDependency(Layers.WorkerOcrAssembly, Layers.Api);

    [Fact]
    public void Service_defaults_depend_on_no_layer() =>
        AssertNoDependency(
            Layers.ServiceDefaultsAssembly,
            Layers.Domain, Layers.Application, Layers.Infrastructure, Layers.Api, Layers.WorkerOcr);

    [Fact]
    public void Domain_and_application_do_not_use_engine_or_vendor_sdks()
    {
        AssertNoDependency(Layers.DomainAssembly, Layers.EngineAndVendorNamespaces);
        AssertNoDependency(Layers.ApplicationAssembly, Layers.EngineAndVendorNamespaces);
    }

    private static void AssertNoDependency(Assembly assembly, params string[] forbiddenNamespaces)
    {
        var result = Types
            .InAssembly(assembly)
            .ShouldNot()
            .HaveDependencyOnAny(forbiddenNamespaces)
            .GetResult();

        var offenders = result.FailingTypeNames ?? [];

        Assert.True(
            result.IsSuccessful,
            $"{assembly.GetName().Name} must not depend on {string.Join(", ", forbiddenNamespaces)}. " +
            $"Offending types: {string.Join(", ", offenders)}.");
    }
}
