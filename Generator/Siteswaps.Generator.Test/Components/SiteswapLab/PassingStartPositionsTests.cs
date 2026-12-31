using FluentAssertions;
using Siteswaps.Generator.Components.SiteswapLab;

namespace Siteswaps.Generator.Test.Components.SiteswapLab;

[TestFixture]
public class PassingStartPositionsTests
{
    [Test]
    public void Rotates_A_Single_Juggler_To_The_Ground_State()
    {
        PassingStartPositions
            .BestRotation(
                [0],
                [
                    [1, 5, 3],
                ],
                [
                    [0, 0, 0],
                ]
            )
            .Should()
            .Be(1);
    }

    [Test]
    public void Keeps_The_Current_Position_When_It_Is_Already_Best()
    {
        PassingStartPositions
            .BestRotation(
                [0],
                [
                    [5, 3, 1],
                ],
                [
                    [0, 0, 0],
                ]
            )
            .Should()
            .Be(0);
    }

    [Test]
    public void Scores_Phased_Passing_Throws_Using_Their_Landing_Slots()
    {
        PassingStartPositions
            .BestRotation(
                [0, 1, 1],
                [
                    [5, 5, 7],
                    [2, 5, 8],
                    [5, 6, 5],
                ],
                [
                    [2, 2, 1],
                    [1, 0, 1],
                    [0, 2, 0],
                ]
            )
            .Should()
            .Be(1);
    }

    [Test]
    public void Marks_The_Early_Landing_For_The_Reported_Pattern()
    {
        PassingStartPositions
            .Rethrows(
                [0, 1, 1],
                [
                    [5, 5, 7],
                    [2, 5, 8],
                    [5, 6, 5],
                ],
                [
                    [2, 2, 1],
                    [1, 0, 1],
                    [0, 2, 0],
                ]
            )
            .Should()
            .BeEquivalentTo(new[] { (Person: 1, Beat: 0) });
    }

    [Test]
    public void Another_Jugglers_Clubs_Do_Not_Change_Local_Rethrows()
    {
        PassingStartPositions
            .Rethrows(
                [0, 0],
                [
                    [1, 5, 3],
                    [9, 9, 9],
                ],
                [
                    [0, 0, 0],
                    [1, 1, 1],
                ]
            )
            .Should()
            .BeEquivalentTo(new[] { (Person: 0, Beat: 0) });
    }

    [Test]
    public void Reported_Two_Person_Pattern_Marks_Only_Bs_Left_Throw()
    {
        PassingStartPositions
            .Rethrows(
                [0, 1],
                [
                    [5, 7, 3, 5, 2],
                    [5, 1, 3, 6, 13],
                ],
                [
                    [1, 1, 1, 1, 0],
                    [0, 0, 0, 1, 0],
                ]
            )
            .Should()
            .BeEquivalentTo(new[] { (Person: 1, Beat: 1) });
    }

    [Test]
    public void Incoming_Passes_Affect_The_Recipients_Exact_Starting_Inventory()
    {
        PassingStartPositions
            .Rethrows(
                [0, 1],
                [
                    [5, 6],
                    [9, 4],
                ],
                [
                    [1, 0],
                    [0, 1],
                ]
            )
            .Should()
            .BeEmpty();
    }

    [Test]
    public void A_Short_Throw_In_A_Ground_State_Is_Not_A_Rethrow()
    {
        PassingStartPositions
            .Rethrows(
                [0],
                [
                    [5, 3, 1],
                ],
                [
                    [0, 0, 0],
                ]
            )
            .Should()
            .BeEmpty();
    }

    [Test]
    public void Prefers_A_Pass_Start_When_Rethrow_Counts_Are_Equal()
    {
        PassingStartPositions
            .BestRotation(
                [0, 0],
                [
                    [2, 2],
                    [2, 2],
                ],
                [
                    [0, 1],
                    [1, 0],
                ]
            )
            .Should()
            .Be(1);
    }

    [Test]
    public void Keeps_The_Current_Pass_Start_When_Scores_Are_Equal()
    {
        PassingStartPositions
            .BestRotation(
                [0, 0],
                [
                    [2, 2],
                    [2, 2],
                ],
                [
                    [1, 0],
                    [0, 1],
                ]
            )
            .Should()
            .Be(0);
    }

    [Test]
    public void Leaves_Incomplete_Patterns_Unchanged()
    {
        PassingStartPositions
            .BestRotation(
                [0],
                [
                    [3, 3],
                ],
                [
                    [null, 0],
                ]
            )
            .Should()
            .Be(0);
    }
}
