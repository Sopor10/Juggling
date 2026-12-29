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
