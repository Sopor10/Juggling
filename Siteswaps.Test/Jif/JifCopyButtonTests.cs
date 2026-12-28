using Bunit;
using FluentAssertions;
using Siteswaps.Jif.Components;
using Siteswaps.Test.Design;

namespace Siteswaps.Test.Jif;

public sealed class JifCopyButtonTests
{
    [Test]
    public void PlaygroundLinkUsesTheReferenceEncoding()
    {
        (string Json, string Encoded)[] examples =
        [
            ("{}", "N4XyA"),
            ("""{"name":"test"}""", "N4IgdghgtgpiBcIAuMDOSQF8g"),
            (
                """{"name":"Überwurf 🏀","throws":[]}""",
                "N4IgdghgtgpiBcIA7AjGAnA7gV3QMwAJAeDcAH9kAGhABcALdAe0wGcEBtAXQF8g"
            ),
        ];
        foreach (var (json, encoded) in examples)
        {
            SiteswapPlaygroundLink
                .Create(json)
                .Should()
                .Be(
                    "https://diagonalrewards.com/juggling/siteswap-playground/?tab=jif&subtab=jif-editor&jif="
                        + encoded
                );
        }
    }

    [Test]
    public void PlaygroundLinkUsesTheCurrentJsonAndOpensInANewTab()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var cut = context.Render<JifCopyButton>(parameters =>
            parameters.Add(component => component.JifJson, "{}")
        );
        var link = cut.Find("a");
        link.GetAttribute("href").Should().Be(SiteswapPlaygroundLink.Create("{}"));
        link.GetAttribute("target").Should().Be("_blank");
        link.GetAttribute("rel").Should().Contain("noopener");

        const string updatedJson = """{"name":"test"}""";
        cut.Render(parameters => parameters.Add(component => component.JifJson, updatedJson));
        cut.Find("a").GetAttribute("href").Should().Be(SiteswapPlaygroundLink.Create(updatedJson));
    }

    [Test]
    public async Task ClickingCopiesTheProvidedJson()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        const string json = """{"name":"test"}""";
        var cut = context.Render<JifCopyButton>(parameters =>
            parameters.Add(component => component.JifJson, json)
        );

        await cut.Find("button").ClickAsync();

        var invocation = context.JSInterop.VerifyInvoke("navigator.clipboard.writeText");
        invocation.Arguments.Should().Equal(new object?[] { json });
        cut.Find("[role=status]").TextContent.Should().NotBeNullOrEmpty();
    }
}
