namespace Siteswap.Details.CausalDiagram;

/// <summary>Assigns the configured cyclic hand order to fixed beat slots.</summary>
public sealed class PassingHandSchedule
{
    private readonly int[] _activeHands;
    private readonly int[] _slotRanks;
    private readonly int[] _phases;
    private readonly int[][] _personHands;
    private readonly bool _globalOrder;

    public PassingHandSchedule(
        IReadOnlyList<int> timeZones,
        IReadOnlyList<int>? handOrder = null,
        IReadOnlySet<int>? disabledHands = null,
        bool globalOrder = true
    )
    {
        ArgumentNullException.ThrowIfNull(timeZones);
        ArgumentOutOfRangeException.ThrowIfLessThan(timeZones.Count, 1);
        var people = timeZones.Count;
        var zones = timeZones.Distinct().Order().ToArray();
        _phases = timeZones.Select(zone => Array.IndexOf(zones, zone)).ToArray();
        var slotPeople = Enumerable
            .Range(0, people)
            .OrderBy(person => _phases[person])
            .ThenBy(person => person)
            .ToArray();
        _slotRanks = new int[people];
        for (var rank = 0; rank < people; rank++)
            _slotRanks[slotPeople[rank]] = rank;

        var normalOrder = NormalOrder(timeZones);
        var order = handOrder ?? normalOrder;
        var disabled = disabledHands ?? new HashSet<int>();
        if (
            order.Count != people * 2
            || !order.Order().SequenceEqual(Enumerable.Range(0, people * 2))
            || disabled.Any(hand => hand < 0 || hand >= people * 2)
        )
            throw new ArgumentException("Invalid hand order or disabled hand.");

        _globalOrder = globalOrder;
        _activeHands = order.Where(hand => !disabled.Contains(hand)).ToArray();
        _personHands = Enumerable
            .Range(0, people)
            .Select(person => _activeHands.Where(hand => hand / 2 == person).ToArray())
            .ToArray();
        if (_personHands.Any(hands => hands.Length == 0))
            throw new ArgumentException("Each person must have at least one active hand.");
    }

    /// <summary>Right hands precede left hands in phase order.</summary>
    public static int[] NormalOrder(IReadOnlyList<int> timeZones)
    {
        var people = Enumerable
            .Range(0, timeZones.Count)
            .OrderBy(person => timeZones[person])
            .ThenBy(person => person)
            .ToArray();
        return people
            .Select(person => person * 2)
            .Concat(people.Select(person => person * 2 + 1))
            .ToArray();
    }

    public int HandAt(int slotPerson, int localBeat)
    {
        if (!_globalOrder)
        {
            var hands = _personHands[slotPerson];
            return hands[((localBeat % hands.Length) + hands.Length) % hands.Length];
        }
        var slot = (long)localBeat * _slotRanks.Length + _slotRanks[slotPerson];
        return _activeHands[
            (int)((slot % _activeHands.Length + _activeHands.Length) % _activeHands.Length)
        ];
    }

    /// <summary>Finds the landing slot at the required phase. A route selects a slot only when several coincide.</summary>
    public int LandingSlot(int sourceSlot, int height, int? route = null)
    {
        var phaseCount = _phases.Max() + 1;
        var phase = ((_phases[sourceSlot] + height) % phaseCount + phaseCount) % phaseCount;
        var candidates = Enumerable
            .Range(0, _phases.Length)
            .Where(person => _phases[person] == phase)
            .ToArray();
        if (route is int selected && candidates.Contains(selected))
            return selected;
        var sourceRank = Enumerable
            .Range(0, _phases.Length)
            .Count(person => person < sourceSlot && _phases[person] == _phases[sourceSlot]);
        return candidates[sourceRank % candidates.Length];
    }

    /// <summary>Number of local beats after which the hand assignment repeats.</summary>
    public int HandPeriod
    {
        get
        {
            if (!_globalOrder)
                return _personHands.Any(hands => hands.Length == 2) ? 2 : 1;
            return _activeHands.Length
                / GreatestCommonDivisor(_activeHands.Length, _slotRanks.Length);
        }
    }

    public static bool IsPass(int fromHand, int toHand) => fromHand / 2 != toHand / 2;

    private static int GreatestCommonDivisor(int a, int b) =>
        b == 0 ? a : GreatestCommonDivisor(b, a % b);
}
