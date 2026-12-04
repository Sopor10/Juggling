using System.Reflection;

namespace Siteswaps.Generator.Test;

[Category("Architecture")]
public class ArchitectureTests
{
    private const string GeneratorNamespace = "Siteswaps.Generator.Core.Generator";
    private const string ComponentsNamespace = "Siteswaps.Generator.Components";

    private static readonly Assembly ComponentsAssembly =
        typeof(Siteswaps.Generator.AssemblyInfo).Assembly;
    private static readonly Assembly GeneratorAssembly =
        typeof(Siteswaps.Generator.Core.Generator.SiteswapGenerator).Assembly;

    [Test]
    public void Generator_Namespace_Must_Be_In_Core_And_Cannot_Reference_Components_Assembly()
    {
        Assert.Multiple(() =>
        {
            Assert.That(
                TypesIn(GeneratorAssembly, GeneratorNamespace),
                Is.Not.Empty,
                $"Expected types in {GeneratorNamespace} to be in {GeneratorAssembly.GetName().Name}."
            );
            Assert.That(
                TypesIn(ComponentsAssembly, GeneratorNamespace),
                Is.Empty,
                $"Types in {GeneratorNamespace} must remain in {GeneratorAssembly.GetName().Name}."
            );
            Assert.That(
                TypesIn(ComponentsAssembly, ComponentsNamespace),
                Is.Not.Empty,
                $"Expected types in {ComponentsNamespace} to be in {ComponentsAssembly.GetName().Name}."
            );
            Assert.That(
                TypesIn(GeneratorAssembly, ComponentsNamespace),
                Is.Empty,
                $"Types in {ComponentsNamespace} must remain in {ComponentsAssembly.GetName().Name}."
            );
            Assert.That(
                ReferencesAssembly(
                    GeneratorAssembly.GetReferencedAssemblies(),
                    ComponentsAssembly.GetName().Name!
                ),
                Is.False,
                $"{GeneratorAssembly.GetName().Name} must not reference {ComponentsAssembly.GetName().Name}; this keeps the Generator and Components namespaces acyclic."
            );
        });
    }

    [Test]
    public void Forbidden_Assembly_Reference_Check_Detects_A_Synthetic_Violation()
    {
        var syntheticReferences = new[] { new AssemblyName(ComponentsAssembly.GetName().Name!) };

        Assert.That(
            ReferencesAssembly(syntheticReferences, ComponentsAssembly.GetName().Name!),
            Is.True
        );
    }

    private static IEnumerable<Type> TypesIn(Assembly assembly, string rootNamespace) =>
        assembly.GetTypes().Where(type => IsInOrUnder(type.Namespace, rootNamespace));

    private static bool IsInOrUnder(string? ns, string rootNamespace) =>
        ns == rootNamespace
        || ns?.StartsWith(rootNamespace + ".", StringComparison.Ordinal) == true;

    private static bool ReferencesAssembly(
        IEnumerable<AssemblyName> references,
        string assemblyName
    ) =>
        references.Any(reference =>
            string.Equals(reference.Name, assemblyName, StringComparison.Ordinal)
        );
}
