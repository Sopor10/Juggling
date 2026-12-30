using FluentAssertions;
using Siteswaps.Generator.Components.SiteswapLab;

namespace Siteswaps.Generator.Test.Components.SiteswapLab;

[TestFixture]
public class PassingHandRoutesTests
{
    [Test]
    public void Shows_Crossing_Self_And_Pass_Using_The_Hand_Names()
    {
        int[] zones = [0, 0];
        int[] order = [0, 2, 1, 3];
        PassingHandRoutes.Route(zones, order, new HashSet<int>(), 0, 0, 1, 0).Should().Be("x");
        PassingHandRoutes.Route(zones, order, new HashSet<int>(), 0, 0, 1, 1).Should().Be("||");
        PassingHandRoutes.Route(zones, order, new HashSet<int>(), 0, 0, 2, 1).Should().Be("x");
    }

    [Test]
    public void Respects_Disabled_Hands_And_Phases()
    {
        PassingHandRoutes
            .Route([0, 1], [0, 2, 1, 3], new HashSet<int> { 1, 3 }, 0, 0, 1, 1)
            .Should()
            .Be("x");
        PassingHandRoutes
            .Route([0, 1], [0, 2, 1, 3], new HashSet<int>(), 0, 0, 2, 1)
            .Should()
            .BeNull();
    }
}
