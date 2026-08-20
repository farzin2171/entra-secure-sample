using FluentAssertions;
using NetArchTest.Rules;

namespace EntraSample.Events.ArchitectureTests;

/// <summary>
/// Constitution Article I addendum / VI: the web slice reaches data only through the Client
/// over HTTP. A Web type depending on a server assembly — or any web-slice type touching EF
/// Core — fails the build, which is what keeps the HTTP boundary real for Phase 3's token flow.
/// </summary>
public class WebLayerRules
{
    [Fact]
    public void WebTypes_DependOnNoServerAssembly()
    {
        var result = Types.InAssembly(AssemblyCatalogue.Web)
            .ShouldNot()
            .HaveDependencyOnAny(
                "EntraSample.Events.Api",
                "EntraSample.Events.Services",
                "EntraSample.Events.Data",
                "EntraSample.Events.Domain")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            "Web must reach data only through Client, over HTTP (Article I addendum); " +
            $"offending types: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }

    [Fact]
    public void WebSliceTypes_DependOnNoEfCoreOrDataType()
    {
        var webSlice = AssemblyCatalogue.Web.GetTypes()
            .Concat(AssemblyCatalogue.Client.GetTypes())
            .ToArray();

        var result = Types.InAssemblies([AssemblyCatalogue.Web, AssemblyCatalogue.Client])
            .ShouldNot()
            .HaveDependencyOnAny(
                "Microsoft.EntityFrameworkCore",
                "EntraSample.Events.Data")
            .GetResult();

        webSlice.Should().NotBeEmpty();
        result.IsSuccessful.Should().BeTrue(
            "the web slice persists nothing and must carry no EF Core or Data reference (Article II); " +
            $"offending types: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }

    [Fact]
    public void WebSliceAssemblies_ReferenceNoEfCoreAssembly()
    {
        // Belt and braces over the type-level rule: even an unused EF Core package reference
        // would show up here as a referenced assembly.
        foreach (var assembly in new[] { AssemblyCatalogue.Web, AssemblyCatalogue.Client })
        {
            assembly.GetReferencedAssemblies()
                .Select(reference => reference.Name)
                .Should().NotContain(
                    name => name!.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal),
                    $"{assembly.GetName().Name} must not reference EF Core (Article II)");
        }
    }

    [Fact]
    public void ServerAssemblies_ReferenceNoIdentityProviderAssembly()
    {
        // FR-023: Phase 3b's Entra ID sign-in is a Web-layer (plus Client's HTTP-boundary seam)
        // concern only; Services, Data, and Domain must stay free of it, mirroring the belt-and-
        // braces EF Core check above.
        foreach (var assembly in new[] { AssemblyCatalogue.Services, AssemblyCatalogue.Data, AssemblyCatalogue.Domain })
        {
            assembly.GetReferencedAssemblies()
                .Select(reference => reference.Name)
                .Should().NotContain(
                    name => name!.StartsWith("Microsoft.Identity", StringComparison.Ordinal),
                    $"{assembly.GetName().Name} must not reference an identity-provider-specific type (FR-023)");
        }
    }
}
