using System.Text.RegularExpressions;
using System.Xml.Linq;
using FluentAssertions;

namespace Siteswaps.Test.CI;

public sealed partial class PlaywrightRunnerVersionTests
{
    [Test]
    public void ValidationRunnerUsesTheProjectPlaywrightVersion()
    {
        var root = FindRepositoryRoot();
        var packages = XDocument.Load(Path.Combine(root, "Directory.Packages.props"));
        var version = packages
            .Descendants("PackageVersion")
            .Single(element => (string?)element.Attribute("Include") == "Microsoft.Playwright")
            .Attribute("Version")!
            .Value;
        var workflow = File.ReadAllText(Path.Combine(root, ".github", "workflows", "PR.yml"));
        var runnerVersions = RunnerVersionPattern().Matches(workflow);

        runnerVersions.Should().NotBeEmpty("validation must use a versioned browser runner");
        runnerVersions
            .Select(match => match.Groups[1].Value)
            .Should()
            .OnlyContain(
                value => value == version,
                "the validation runner must provide the browser for the Playwright package version"
            );
        var dockerfile = File.ReadAllText(
            Path.Combine(root, ".github", "runner-image", "Dockerfile")
        );
        var defaultVersion = DockerVersionPattern().Match(dockerfile);
        defaultVersion.Success.Should().BeTrue("the runner image must declare its browser version");
        defaultVersion.Groups[1].Value.Should().Be(version);
    }

    private static string FindRepositoryRoot()
    {
        for (
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            directory is not null;
            directory = directory.Parent
        )
        {
            if (File.Exists(Path.Combine(directory.FullName, "Directory.Packages.props")))
                return directory.FullName;
        }

        throw new DirectoryNotFoundException("Could not find Directory.Packages.props.");
    }

    [GeneratedRegex("image-juggling-runner:chromium-([0-9]+\\.[0-9]+\\.[0-9]+)")]
    private static partial Regex RunnerVersionPattern();

    [GeneratedRegex("(?m)^ARG PLAYWRIGHT_VERSION=([0-9]+\\.[0-9]+\\.[0-9]+)$")]
    private static partial Regex DockerVersionPattern();
}
