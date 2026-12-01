using System.Diagnostics;
using System.Text;
using Siteswaps.Generator.Core.Generator;

namespace Siteswaps.Generator.Api.Test;

internal static class RustGeneratorAdapter
{
    private static readonly Lazy<string> RepoRoot = new(FindRepoRoot);
    private static readonly Lazy<bool> ReleaseBuild = new(BuildRelease);

    public static IReadOnlyList<Siteswap> Generate(SiteswapGeneratorInput input)
    {
        var root = RepoRoot.Value;
        EnsureBuild();
        var exe = CliPath(root);
        var args =
            $"{input.Period} {input.NumberOfObjects} {input.MinHeight} {input.MaxHeight} {input.StopCriteria.MaxNumberOfResults}";
        var result = Run(exe, args, root);
        return Parse(result);
    }

    public static IReadOnlyList<Siteswap> GenerateJson(string requestJson)
    {
        var root = RepoRoot.Value;
        EnsureBuild();
        var exe = CliPath(root);
        return Parse(Run(exe, "--json", root, requestJson));
    }

    private static Siteswap[] Parse((int ExitCode, string Output, string Error) result)
    {
        if (result.ExitCode != 0)
            throw new InvalidOperationException($"Rust generator failed:\n{result.Error}");

        return result
            .Output.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => Siteswap.CreateFromCorrect(line.Split(',').Select(int.Parse).ToArray()))
            .ToArray();
    }

    private static bool BuildRelease()
    {
        var root = RepoRoot.Value;
        var manifest = Path.Combine(root, "rust", "siteswaps-generator", "Cargo.toml");
        var cargo = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".cargo",
            "bin",
            "cargo"
        );
        var result = Run(
            File.Exists(cargo) ? cargo : "cargo",
            $"build --release --manifest-path \"{manifest}\"",
            root
        );
        if (result.ExitCode != 0)
            throw new InvalidOperationException(
                $"Rust generator build failed:\n{result.Output}\n{result.Error}"
            );
        return true;
    }

    private static void EnsureBuild() => _ = ReleaseBuild.Value;

    private static string CliPath(string root) =>
        Path.Combine(
            root,
            "rust",
            "siteswaps-generator",
            "target",
            "release",
            OperatingSystem.IsWindows() ? "siteswaps-gen.exe" : "siteswaps-gen"
        );

    private static (int ExitCode, string Output, string Error) Run(
        string file,
        string arguments,
        string cwd,
        string? stdin = null
    )
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo(file, arguments)
            {
                WorkingDirectory = cwd,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                RedirectStandardInput = true,
                UseShellExecute = false,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            },
        };
        process.Start();
        if (stdin is not null)
        {
            process.StandardInput.Write(stdin);
            process.StandardInput.Close();
        }
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        process.WaitForExit();
        return (process.ExitCode, stdout.GetAwaiter().GetResult(), stderr.GetAwaiter().GetResult());
    }

    private static string FindRepoRoot()
    {
        for (
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            dir is not null;
            dir = dir.Parent
        )
            if (
                File.Exists(Path.Combine(dir.FullName, "rust", "siteswaps-generator", "Cargo.toml"))
            )
                return dir.FullName;
        throw new DirectoryNotFoundException(
            "Could not locate rust/siteswaps-generator/Cargo.toml from the test output directory."
        );
    }
}
