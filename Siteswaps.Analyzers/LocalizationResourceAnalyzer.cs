using System.Collections.Immutable;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace Siteswaps.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class LocalizationResourceAnalyzer : DiagnosticAnalyzer
{
    public const string MissingTranslationId = "SITESWAPS003";

    private static readonly DiagnosticDescriptor MissingTranslationRule = new(
        MissingTranslationId,
        "Missing localization entry",
        "Resource '{0}' is missing the '{1}' entry for used key '{2}'",
        "Localization",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        customTags: [WellKnownDiagnosticTags.CompilationEnd]
    );

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        [MissingTranslationRule];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationAction(AnalyzeResources);
    }

    private static void AnalyzeResources(CompilationAnalysisContext context)
    {
        var sourceTrees = context
            .Compilation.SyntaxTrees.Select(tree => new { Tree = tree, Path = GetSourcePath(tree) })
            .Where(item => item.Path is not null)
            .ToArray();
        if (sourceTrees.Length == 0)
        {
            return;
        }

        var resources = context
            .Options.AdditionalFiles.Where(file =>
                file.Path.EndsWith(".resx", StringComparison.OrdinalIgnoreCase)
            )
            .Select(file => TryReadResource(file))
            .Where(resource => resource is not null)
            .Cast<ResourceFile>()
            .ToDictionary(resource => NormalizePath(resource.Path), StringComparer.OrdinalIgnoreCase);

        var usages = new Dictionary<string, SourceKeys>(StringComparer.OrdinalIgnoreCase);
        foreach (var sourceTree in sourceTrees)
        {
            var keys = TryReadUsedKeys(sourceTree.Tree);
            if (keys.Count == 0)
            {
                continue;
            }

            var sourcePath = sourceTree.Path!;
            var neutralPath = NormalizePath(GetNeutralResourcePath(sourcePath));
            if (usages.TryGetValue(neutralPath, out var existing))
            {
                existing.Keys.UnionWith(keys);
            }
            else
            {
                usages.Add(neutralPath, new SourceKeys(sourcePath, keys));
            }
        }

        foreach (var usage in usages)
        {
            var neutralPath = usage.Key;
            var source = usage.Value;
            resources.TryGetValue(neutralPath, out var neutral);
            foreach (var key in source.Keys)
            {
                if (neutral is null || !neutral.Keys.Contains(key))
                {
                    ReportMissing(context, source.Path, neutralPath, "en", key);
                }

                foreach (var culture in new[] { "de", "he" })
                {
                    var localizedPath = NormalizePath(GetLocalizedPath(neutralPath, culture));
                    if (
                        !resources.TryGetValue(localizedPath, out var localized)
                        || !localized.Keys.Contains(key)
                    )
                    {
                        ReportMissing(context, source.Path, localizedPath, culture, key);
                    }
                }
            }
        }
    }

    private static string? GetSourcePath(SyntaxTree tree)
    {
        if (tree.FilePath.EndsWith(".razor.cs", StringComparison.OrdinalIgnoreCase))
        {
            return tree.FilePath;
        }

        var checksumPath = tree
            .GetRoot()
            .DescendantTrivia(descendIntoTrivia: true)
            .Select(trivia => trivia.GetStructure())
            .OfType<PragmaChecksumDirectiveTriviaSyntax>()
            .Select(directive => directive.File.ValueText)
            .FirstOrDefault(path => path.EndsWith(".razor", StringComparison.OrdinalIgnoreCase));

        if (checksumPath is not null)
        {
            return checksumPath;
        }

        return tree
            .GetRoot()
            .DescendantTrivia(descendIntoTrivia: true)
            .Select(trivia => trivia.GetStructure())
            .OfType<LineDirectiveTriviaSyntax>()
            .Select(directive => directive.File.ValueText)
            .FirstOrDefault(path => path?.EndsWith(".razor", StringComparison.OrdinalIgnoreCase) == true);
    }

    private static HashSet<string> TryReadUsedKeys(SyntaxTree tree) =>
        new(
            tree.GetRoot()
                .DescendantNodes()
                .OfType<ElementAccessExpressionSyntax>()
                .Where(IsLocalizerAccess)
                .SelectMany(access => access.ArgumentList.Arguments.Take(1))
                .Select(argument => argument.Expression)
                .OfType<LiteralExpressionSyntax>()
                .Where(literal => literal.IsKind(SyntaxKind.StringLiteralExpression))
                .Select(literal => literal.Token.ValueText),
            StringComparer.Ordinal
        );

    private static bool IsLocalizerAccess(ElementAccessExpressionSyntax access) =>
        access.Expression switch
        {
            IdentifierNameSyntax identifier => identifier.Identifier.ValueText == "L",
            MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText == "L",
            _ => false,
        };

    private static string GetNeutralResourcePath(string sourcePath)
    {
        var sourceSuffix = sourcePath.EndsWith(".razor.cs", StringComparison.OrdinalIgnoreCase)
            ? ".razor.cs"
            : ".razor";
        var resourceBasePath = sourcePath.Substring(0, sourcePath.Length - sourceSuffix.Length);
        return resourceBasePath + ".resx";
    }

    private static void ReportMissing(
        CompilationAnalysisContext context,
        string sourcePath,
        string resourcePath,
        string culture,
        string key
    ) =>
        context.ReportDiagnostic(
            Diagnostic.Create(
                MissingTranslationRule,
                StartOfFile(sourcePath),
                Path.GetFileName(resourcePath),
                culture,
                key
            )
        );

    private static ResourceFile? TryReadResource(AdditionalText file)
    {
        var source = file.GetText();
        if (source is null)
        {
            return null;
        }

        try
        {
            var document = XDocument.Parse(source.ToString());
            var dataElements = document.Root?.Elements("data");
            if (dataElements is null)
            {
                return null;
            }

            var keys = new HashSet<string>(
                dataElements
                    .Select(element => (string?)element.Attribute("name"))
                    .Where(key => !string.IsNullOrWhiteSpace(key))
                    .Select(key => key!),
                StringComparer.Ordinal
            );

            return new ResourceFile(file.Path, GetCulture(file.Path), keys);
        }
        catch
        {
            return null;
        }
    }

    private static string? GetCulture(string path)
    {
        var fileName = Path.GetFileName(path);
        if (fileName.EndsWith(".de.resx", StringComparison.OrdinalIgnoreCase))
        {
            return "de";
        }

        if (fileName.EndsWith(".he.resx", StringComparison.OrdinalIgnoreCase))
        {
            return "he";
        }

        return null;
    }

    private static string GetLocalizedPath(string neutralPath, string culture)
    {
        var extensionLength = Path.GetExtension(neutralPath).Length;
        return neutralPath.Substring(0, neutralPath.Length - extensionLength) + $".{culture}.resx";
    }

    private static string NormalizePath(string path) => Path.GetFullPath(path);

    private static Location StartOfFile(string path) =>
        Location.Create(
            path,
            new TextSpan(0, 0),
            new LinePositionSpan(new LinePosition(0, 0), new LinePosition(0, 0))
        );

    private sealed class ResourceFile(string path, string? culture, HashSet<string> keys)
    {
        public string Path { get; } = path;

        public string? Culture { get; } = culture;

        public HashSet<string> Keys { get; } = keys;
    }

    private sealed class SourceKeys(string path, HashSet<string> keys)
    {
        public string Path { get; } = path;

        public HashSet<string> Keys { get; } = keys;
    }
}
