using FluentAssertions;
using Siteswap.Details.CausalDiagram;

namespace Siteswaps.Test.CausalDiagram;

public class PassingHandScheduleTests
{
    [Test]
    public void ReversedHandsAndDisabledHands_AreUsedForBothEndsOfThrows()
    {
        int[] order = [1, 2, 0, 3];
        HashSet<int> disabled = [2];
        var schedule = new PassingHandSchedule([0, 1], order, disabled);
        schedule.HandAt(0, 0).Should().Be(1);
        schedule.HandAt(1, 0).Should().Be(0);
        schedule.HandAt(0, 1).Should().Be(3);
        schedule.LandingSlot(0, 1).Should().Be(1);
        schedule.LandingSlot(0, 6).Should().Be(0);
        PassingHandSchedule.IsPass(schedule.HandAt(0, 0), schedule.HandAt(1, 0)).Should().BeFalse();

        var diagram = PassingDiagramBuilder.Build(
            [0, 1],
            [new[] { 1, 1 }, new[] { 1, 1 }],
            [new[] { 0, 0 }, new[] { 1, 1 }],
            order,
            disabled,
            useGlobalHandOrder: true
        );
        foreach (var node in diagram.Throws)
        {
            var time = (int)node.Time;
            var slot = time % 2;
            var beat = time / 2;
            var expected = schedule.HandAt(slot, beat);
            node.Hand.Person.Name.Should().Be(expected / 2 == 0 ? "A" : "B");
            node.Hand.Name.Should().Be(expected % 2 == 0 ? "R" : "L");
            var target = diagram.Hands[node.ToLimb!.Value];
            var expectedTarget = schedule.HandAt(1 - slot, beat + slot);
            target.Person.Name.Should().Be(expectedTarget / 2 == 0 ? "A" : "B");
            target.Name.Should().Be(expectedTarget % 2 == 0 ? "R" : "L");
        }
    }

    [Test]
    public void SimultaneousSlots_UseSourceRankUnlessRouteIsSpecified()
    {
        var schedule = new PassingHandSchedule([0, 0, 1, 1]);
        schedule.LandingSlot(0, 1).Should().Be(2);
        schedule.LandingSlot(1, 1).Should().Be(3);
        schedule.LandingSlot(0, 1, 3).Should().Be(3);
    }

    [Test]
    public void HeightSix_UsesTheHandAtTheLandingBeat()
    {
        var diagram = PassingDiagramBuilder.Build(
            [0, 1],
            [new[] { 6, 6 }, new[] { 6, 6 }],
            [new[] { 0, 0 }, new[] { 1, 1 }],
            [0, 1, 2, 3],
            useGlobalHandOrder: true
        );
        var first = diagram.Throws.Single(node => node.Time == 0);
        first.Hand.Should().Be(new Hand("R", new Person("A")));
        diagram.Hands[first.ToLimb!.Value].Should().Be(new Hand("R", new Person("B")));
        PassingHandSchedule.IsPass(0, 2).Should().BeTrue();
        diagram.HeightOf(first).Should().Be(6);
    }

    [Test]
    public void InvalidConfigurations_AreRejected()
    {
        Action duplicate = () => _ = new PassingHandSchedule([0, 1], [0, 1, 1, 3]);
        Action noHand = () =>
            _ = new PassingHandSchedule([0, 1], [0, 1, 2, 3], new HashSet<int> { 0, 1 });
        duplicate.Should().Throw<ArgumentException>();
        noHand.Should().Throw<ArgumentException>();
    }
}
