using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Siteswaps.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class NoVerifyAutoVerifyAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "SITESWAPS002";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Do not auto-accept Verify snapshots",
        "Verify AutoVerify is forbidden; review changes with 'dotnet verify review' and accept intended snapshots with 'dotnet verify accept'",
        "Reliability",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeInvocation, SyntaxKind.InvocationExpression);
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        var method =
            context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol
            as IMethodSymbol;
        if (
            method?.Name == "AutoVerify"
            && method.ContainingNamespace.ToDisplayString() == "VerifyTests"
        )
        {
            context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation()));
        }
    }
}
