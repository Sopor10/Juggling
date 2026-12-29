using FluentAssertions;
using Siteswap.Details.CausalDiagram;
using Siteswaps.Components.Details;

namespace Siteswaps.Test.CausalDiagram;

public class PassingHandConfigurationTests
{
    [Test]
    public void ConfiguredHands_AreUsedForJifLimbIndicesAndThrows()
    {
        IReadOnlyList<IReadOnlyList<int>> heights = [new[] { 2, 2 }, new[] { 2, 2 }];
        IReadOnlyList<IReadOnlyList<int>> targets = [new[] { 0, 0 }, new[] { 1, 1 }];
        var diagram = PassingDiagramBuilder.Build(
            [0, 0],
            heights,
            targets,
            [3, 0, 2, 1],
            new HashSet<int> { 0 }
        );
        var jif = JifMapper.Map(diagram);

        jif.Limbs!.Select(limb => (limb.Juggler, limb.Type))
            .Should()
            .Equal((1, "left hand"), (0, "right hand"), (1, "right hand"), (0, "left hand"));
        jif.Throws!.Where(item => item.Time == 0)
            .Select(item => (item.From, item.To))
            .Should()
            .Equal(((int?)3, (int?)3), ((int?)0, (int?)0));
        jif.Throws.Should().OnlyContain(item => item.From != 1 && item.To != 1);
    }

    [Test]
    public void DisablingBothHandsForOnePerson_IsRejected()
    {
        Action build = () =>
            PassingDiagramBuilder.Build(
                [0],
                [new[] { 2 }],
                [new[] { 0 }],
                [0, 1],
                new HashSet<int> { 0, 1 }
            );
        build.Should().Throw<ArgumentException>();
    }
}
