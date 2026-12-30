using System.Text.Json;
using FluentAssertions;
using Siteswaps.Generator.Components.SiteswapLab;
using Siteswaps.Jif.Components;

namespace Siteswaps.Generator.Test.Components.SiteswapLab;

[TestFixture]
public class SiteswapLabJifMapperTests
{
    [TestCase(0, 2, false)]
    [TestCase(2, 2, true)]
    [TestCase(3, 2, true)]
    [TestCase(4, 2, false)]
    [TestCase(2, 1, false)]
    public void Rethrow_Matches_Backward_Causal_Step(int height, int stretch, bool expected)
    {
        Siteswaps.Generator.Components.SiteswapLab.SiteswapLabJifMapper
            .IsRethrowHeight(height, stretch).Should().Be(expected);
    }


    [Test]
    public void Linked_Three_Person_Self_Pattern_Maps_To_Passist()
    {
        IReadOnlyList<int>[] heights =
        [
            [6, 6, 6, 6, 6],
            [6, 6, 6, 6, 6],
            [6, 6, 6, 6, 6],
        ];
        IReadOnlyList<int>[] targets =
        [
            [0, 0, 0, 0, 0],
            [1, 1, 1, 1, 1],
            [2, 2, 2, 2, 2],
        ];
        var json = SiteswapLabJifMapper.MapViaCausalDiagram(
            [0, 1, 1],
            heights,
            targets,
            "club",
            JugglerLayoutPresets.CreateWvLayout([0, 1, 1]),
            [0, 1, 2, 3, 4, 5]
        );
        using var document = JsonDocument.Parse(json);
        document.RootElement.GetProperty("jugglers").GetArrayLength().Should().Be(3);
        document.RootElement.GetProperty("props").GetArrayLength().Should().Be(9);
        document.RootElement.GetProperty("throws").GetArrayLength().Should().BeGreaterThan(0);
    }
}
