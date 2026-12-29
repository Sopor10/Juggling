using Siteswap.Details.StateDiagram;

namespace Siteswaps.Test;

public class StateGraphWalkTest
{
    [Test]
    public void ClosedWalkProducesSiteswap()
    {
        var walk = new StateGraphWalk(State.GroundState(3), 5);
        Assert.That(walk.Result, Is.Null);
        walk.Select(0, 4);
        Assert.That(walk.IsClosed, Is.False);
        walk.Select(1, 2);
        Assert.That(walk.IsClosed, Is.True);
        Assert.That(walk.Result!.ToString(), Is.EqualTo("42"));
        Assert.Throws<InvalidOperationException>(() => walk.Select(2, 3));
        walk.Undo();
        Assert.That(walk.IsClosed, Is.False);
        Assert.That(walk.Result, Is.Null);
    }

    [Test]
    public void SelectingEarlierTransitionReplacesTheRest()
    {
        var walk = new StateGraphWalk(State.GroundState(3), 5);
        walk.Select(0, 4);
        walk.Select(1, 2);
        walk.Select(0, 3);
        Assert.That(walk.Steps.Count, Is.EqualTo(1));
        Assert.That(walk.Result!.ToString(), Is.EqualTo("3"));
    }

    [Test]
    public void InvalidTransitionLeavesPathUnchanged()
    {
        var walk = new StateGraphWalk(State.GroundState(3), 5);
        walk.Select(0, 4);
        Assert.Throws<ArgumentException>(() => walk.Select(0, 0));
        Assert.That(walk.Steps.Count, Is.EqualTo(1));
        Assert.That(walk.Steps[0].Data, Is.EqualTo(4));
    }

    [Test]
    public void UrlRestoresSettingsAndOpenOrClosedWalk()
    {
        Assert.That(StateGraphUrlState.TryRestore("3", "5", "7", "4", out var open), Is.True);
        Assert.That(open.Current.StateRepresentation(), Is.EqualTo("1101"));
        Assert.That(open.Steps.Select(edge => edge.Data), Is.EqualTo(new[] { 4 }));

        Assert.That(StateGraphUrlState.TryRestore("3", "5", "7", "4,2", out var closed), Is.True);
        Assert.That(closed.Result!.ToString(), Is.EqualTo("42"));
        Assert.That(StateGraphUrlState.TryRestore("3", "5", "11", null, out var custom), Is.True);
        Assert.That(custom.Start.Value, Is.EqualTo(11u));
    }

    [TestCase("0", "5", "7", null)]
    [TestCase("3", "13", "7", null)]
    [TestCase("3", "5", "3", null)]
    [TestCase("3", "5", "7", "0")]
    [TestCase("3", "5", "7", "3,4")]
    [TestCase("3", "5", "7", "4,,2")]
    public void InvalidUrlFallsBackToDefault(
        string objects,
        string max,
        string start,
        string? throws
    )
    {
        Assert.That(
            StateGraphUrlState.TryRestore(objects, max, start, throws, out var walk),
            Is.False
        );
        Assert.That(walk.Start.Value, Is.EqualTo(7u));
        Assert.That(walk.MaxHeight, Is.EqualTo(5));
        Assert.That(walk.Steps, Is.Empty);
    }

    [Test]
    public void RewindRemovesTheSelectedStepAndItsSuffix()
    {
        var walk = new StateGraphWalk(State.GroundState(3), 5);
        walk.Select(0, 4);
        walk.Select(1, 2);
        walk.Rewind(1);
        Assert.That(walk.Steps.Count, Is.EqualTo(1));
        Assert.That(walk.CanExtend, Is.True);
        Assert.Throws<ArgumentOutOfRangeException>(() => walk.Rewind(2));
        walk.Rewind(0);
        Assert.That(walk.Current, Is.EqualTo(walk.Start));
    }

    [Test]
    public void FreeBeatHasOnlyZeroTransition()
    {
        var walk = new StateGraphWalk(new State(0, 1, 1), 5);
        Assert.That(walk.TransitionsAt(0).Select(e => e.Data), Is.EqualTo(new[] { 0 }));
        walk.Select(0, 0);
        Assert.That(walk.Current, Is.EqualTo(new State(1, 1)));
    }
}
