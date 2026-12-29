using Siteswap.Details.StateDiagram.Graph;

namespace Siteswap.Details.StateDiagram;

/// <summary>A walk through legal state transitions. Returning to the start closes the walk.</summary>
public sealed class StateGraphWalk
{
    public const int MaxLength = Siteswap.MaxPeriodLength;
    private readonly List<Edge<State, int>> _steps = [];

    public StateGraphWalk(State start, int maxHeight)
    {
        ArgumentNullException.ThrowIfNull(start);
        if (maxHeight is < 1 or > 12 || start.Value >= (1u << maxHeight))
            throw new ArgumentOutOfRangeException(nameof(maxHeight));

        Start = start;
        MaxHeight = maxHeight;
    }

    public State Start { get; }
    public int MaxHeight { get; }
    public IReadOnlyList<Edge<State, int>> Steps => _steps.AsReadOnly();
    public State Current => _steps.Count == 0 ? Start : _steps[^1].N2;
    public bool IsClosed => _steps.Count > 0 && Current == Start;
    public bool CanExtend => !IsClosed && _steps.Count < MaxLength;

    public IEnumerable<Edge<State, int>> TransitionsAt(int step)
    {
        if (step < 0 || step > _steps.Count)
            throw new ArgumentOutOfRangeException(nameof(step));
        var state = step == 0 ? Start : _steps[step - 1].N2;
        return state.Transitions(MaxHeight);
    }

    // Selecting an earlier transition replaces the remainder of the walk.
    public void Select(int step, int value)
    {
        if (step < 0 || step > _steps.Count || step >= MaxLength)
            throw new ArgumentOutOfRangeException(nameof(step));

        if (step == _steps.Count && !CanExtend)
            throw new InvalidOperationException("The walk cannot be extended.");

        var edge = TransitionsAt(step).SingleOrDefault(e => e.Data == value)
            ?? throw new ArgumentException("The transition is not available.", nameof(value));
        _steps.RemoveRange(step, _steps.Count - step);
        _steps.Add(edge);
    }

    public void Rewind(int step)
    {
        if (step < 0 || step > _steps.Count)
            throw new ArgumentOutOfRangeException(nameof(step));
        _steps.RemoveRange(step, _steps.Count - step);
    }

    public void Undo()
    {
        if (_steps.Count > 0)
            _steps.RemoveAt(_steps.Count - 1);
    }

    public Siteswap? Result => IsClosed ? new Siteswap(_steps.Select(e => e.Data).ToArray()) : null;
}
