using Bunit;
using FluentAssertions;
using Siteswaps.Jif.Components;
using Siteswaps.Test.Design;

namespace Siteswaps.Test.Jif;

public sealed class JifCopyButtonTests
{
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
