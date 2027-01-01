using System.Reflection;
using Xunit;

namespace RpgForge.Architecture.Tests;

public sealed class LayerIsolationTests
{
    [Fact]
    public void CoreLayers_MustNotReferenceGodot()
    {
        var assemblies = new[]
        {
            LoadAssembly("RpgForge.Domain"),
            LoadAssembly("RpgForge.Application"),
            LoadAssembly("RpgForge.Infrastructure")
        };

        foreach (var assembly in assemblies)
        {
            var refs = assembly.GetReferencedAssemblies().Select(r => r.Name ?? string.Empty).ToList();
            Assert.DoesNotContain(refs, name => name.StartsWith("Godot", StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public void Domain_MustNotReferenceApplicationOrInfrastructure()
    {
        var refs = LoadAssembly("RpgForge.Domain")
            .GetReferencedAssemblies()
            .Select(r => r.Name ?? string.Empty)
            .ToList();

        Assert.DoesNotContain("RpgForge.Application", refs);
        Assert.DoesNotContain("RpgForge.Infrastructure", refs);
        Assert.DoesNotContain("RpgForge.Presentation", refs);
    }

    [Fact]
    public void Application_MustNotReferenceInfrastructureOrPresentation()
    {
        var refs = LoadAssembly("RpgForge.Application")
            .GetReferencedAssemblies()
            .Select(r => r.Name ?? string.Empty)
            .ToList();

        Assert.DoesNotContain("RpgForge.Infrastructure", refs);
        Assert.DoesNotContain("RpgForge.Presentation", refs);
    }

    [Fact]
    public void Infrastructure_MustNotReferencePresentation()
    {
        var refs = LoadAssembly("RpgForge.Infrastructure")
            .GetReferencedAssemblies()
            .Select(r => r.Name ?? string.Empty)
            .ToList();

        Assert.DoesNotContain("RpgForge.Presentation", refs);
    }

    private static Assembly LoadAssembly(string name) => Assembly.Load(name);
}
