using FluentAssertions;
using Siteswaps.Generator.Components.SiteswapLab;

namespace Siteswaps.Generator.Test.Components.SiteswapLab;

[TestFixture]
public class PassingStartPositionsTests
{
    [Test]
    public void Rotates_A_Single_Juggler_To_The_Ground_State()
    {
        PassingStartPositions.BestRotation([0], [[1, 5, 3]], [[0, 0, 0]])
            .Should().Be(1);
    }

    [Test]
    public void Keeps_The_Current_Position_When_It_Is_Already_Best()
    {
        PassingStartPositions.BestRotation([0], [[5, 3, 1]], [[0, 0, 0]])
            .Should().Be(0);
    }

    [Test]
    public void Scores_Phased_Passing_Throws_Using_Their_Landing_Slots()
    {
        PassingStartPositions.BestRotation(
            [0, 1, 1],
            [[5, 5, 7], [2, 5, 8], [5, 6, 5]],
            [[2, 2, 1], [1, 0, 1], [0, 2, 0]]
        ).Should().Be(1);
    }

    [Test]
    public void Marks_The_Early_Landing_For_The_Reported_Pattern()
    {
        PassingStartPositions.Rethrows(
            [0, 1, 1],
            [[5, 5, 7], [2, 5, 8], [5, 6, 5]],
            [[2, 2, 1], [1, 0, 1], [0, 2, 0]]
        ).Should().BeEquivalentTo(new[] { (Person: 1, Beat: 0) });
    }

    [Test]
    public void A_Short_Throw_In_A_Ground_State_Is_Not_A_Rethrow()
    {
        PassingStartPositions.Rethrows([0], [[5, 3, 1]], [[0, 0, 0]])
            .Should().BeEmpty();
    }

    [Test]
    public void Leaves_Incomplete_Patterns_Unchanged()
    {
        PassingStartPositions.BestRotation([0], [[3, 3]], [[null, 0]])
            .Should().Be(0);
    }
}
