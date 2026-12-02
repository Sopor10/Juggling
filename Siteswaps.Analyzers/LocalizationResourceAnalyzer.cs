using System.Collections.Immutable;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace Siteswaps.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class LocalizationResourceAnalyzer : DiagnosticAnalyzer
{
    public const string MissingTranslationId = "SITESWAPS002";

    private static readonly DiagnosticDescriptor MissingTranslationRule = new(
        MissingTranslationId,
        "Missing localization entry",
        "Resource '{0}' is missing the '{1}' entry for key '{2}'",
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
        if (
            !context.Options.AnalyzerConfigOptionsProvider.GlobalOptions.TryGetValue(
                "build_property.MSBuildProjectName",
                out var projectName
            ) || !string.Equals(projectName, "Webassembly", StringComparison.Ordinal)
        )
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
            .ToDictionary(
                resource => NormalizePath(resource.Path),
                StringComparer.OrdinalIgnoreCase
            );

        foreach (var neutral in resources.Values.Where(resource => resource.Culture is null))
        {
            foreach (var culture in new[] { "de", "he" })
            {
                var localizedPath = NormalizePath(GetLocalizedPath(neutral.Path, culture));
                resources.TryGetValue(localizedPath, out var localized);

                foreach (var key in neutral.Keys)
                {
                    if (localized is null || !localized.Keys.Contains(key))
                    {
                        var diagnosticPath = localized?.Path ?? neutral.Path;
                        context.ReportDiagnostic(
                            Diagnostic.Create(
                                MissingTranslationRule,
                                StartOfFile(diagnosticPath),
                                Path.GetFileName(diagnosticPath),
                                culture,
                                key
                            )
                        );
                        continue;
                    }
                }

            }
        }
    }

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
        var extension = Path.GetExtension(neutralPath);
        return neutralPath.Substring(0, neutralPath.Length - extension.Length)
            + $".{culture}"
            + extension;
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
}
