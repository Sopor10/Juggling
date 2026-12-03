using System.Collections.Immutable;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Siteswaps.Analyzers;

namespace Siteswaps.Test.Analyzers;

[Category("MainOnly")]
public sealed class NoVerifyAutoVerifyAnalyzerTests
{
    private static readonly ImmutableArray<MetadataReference> PlatformReferences =
    [
        MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
    ];

    [Test]
    public async Task ReportsVerifyAutoVerifyInvocationWithCliGuidance()
    {
        const string source = """
            namespace VerifyTests
            {
                public sealed class VerifySettings
                {
                    public VerifySettings AutoVerify() => this;
                }
            }

            class SnapshotTest
            {
                void Configure() => new VerifyTests.VerifySettings().AutoVerify();
            }
            """;

        var diagnostics = await Analyze(source);

        var diagnostic = diagnostics.Single();
        Assert.That(diagnostic.Id, Is.EqualTo(NoVerifyAutoVerifyAnalyzer.DiagnosticId));
        Assert.That(
            diagnostic.GetMessage(CultureInfo.InvariantCulture),
            Is.EqualTo(
                "Verify AutoVerify is forbidden; review changes with 'dotnet verify review' and accept intended snapshots with 'dotnet verify accept'"
            )
        );
    }

    [Test]
    public async Task IgnoresAutoVerifyMethodsOutsideVerifyTestsNamespace()
    {
        const string source = """
            namespace MyProject
            {
                public sealed class VerifySettings
                {
                    public VerifySettings AutoVerify() => this;
                }
            }

            class SnapshotTest
            {
                void Configure() => new MyProject.VerifySettings().AutoVerify();
            }
            """;

        var diagnostics = await Analyze(source);

        Assert.That(diagnostics, Is.Empty);
    }

    [Test]
    public async Task IgnoresOtherMembersInVerifyTestsNamespace()
    {
        const string source = """
            namespace VerifyTests
            {
                public sealed class VerifySettings
                {
                    public VerifySettings UseDirectory(string path) => this;
                }
            }

            class SnapshotTest
            {
                void Configure() => new VerifyTests.VerifySettings().UseDirectory("Snapshots");
            }
            """;

        var diagnostics = await Analyze(source);

        Assert.That(diagnostics, Is.Empty);
    }

    private static async Task<ImmutableArray<Diagnostic>> Analyze(string source)
    {
        var compilation = CSharpCompilation.Create(
            "AnalyzerTestAssembly",
            [CSharpSyntaxTree.ParseText(source)],
            PlatformReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
        );

        return await compilation
            .WithAnalyzers(
                ImmutableArray.Create<DiagnosticAnalyzer>(new NoVerifyAutoVerifyAnalyzer())
            )
            .GetAnalyzerDiagnosticsAsync();
    }
}
