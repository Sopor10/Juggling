using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Siteswap.Details.StateDiagram;

namespace Siteswap.Details;

public record Siteswap
{
    /// <summary>
    /// Upper bound for period length when parsing or iterating user-supplied notation.
    /// Keeps loop bounds independent of unbounded query/input size.
    /// </summary>
    public const int MaxPeriodLength = 64;

    public CyclicArray<int> Items { get; }

    public Siteswap(CyclicArray<int> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (items.Length is < 1 or > MaxPeriodLength || !IsValid(items))
        {
            throw new ArgumentException("The values do not form a valid siteswap.", nameof(items));
        }

        Items = items;
    }

    public Siteswap(params int[] items)
        : this(new CyclicArray<int>(items)) { }

    public int Length => Items.Length;

    public int this[int i] => Items[i];

    public State State => StateGenerator.CalculateState(Items.EnumerateValues(1).ToArray());

    public Period Period => new(Items.Length);

    public Interface Interface
    {
        get
        {
            var length = BoundPeriodLength(Items.Length);
            var result = new int[length];

            for (var i = 0; i < length; i++)
                result[(i + Items[i]) % length] = Items[i];

            return new Interface(result.ToImmutableList());
        }
    }

    public virtual bool Equals(Siteswap? other)
    {
        if (other is null)
            return false;
        if (ReferenceEquals(this, other))
            return true;
        return ToString().Equals(other.ToString());
    }

    public static bool TryCreate(string value, [NotNullWhen(true)] out Siteswap? siteswap)
    {
        siteswap = null;
        if (string.IsNullOrEmpty(value) || value.Length > MaxPeriodLength)
        {
            return false;
        }

        return TryCreate(value.Select(ToInt), out siteswap);
    }

    private static int BoundPeriodLength(int length) => Math.Clamp(length, 0, MaxPeriodLength);

    private static int ToInt(char c)
    {
        var tryParse = int.TryParse(c.ToString(), out var value);
        if (tryParse)
            return value;

        return c - 87;
    }

    public static bool TryCreate(IEnumerable<int> items, [NotNullWhen(true)] out Siteswap? siteswap)
    {
        return TryCreate(items.ToCyclicArray(), out siteswap);
    }

    private static bool TryCreate(
        CyclicArray<int> items,
        [NotNullWhen(true)] out Siteswap? siteswap
    )
    {
        if (items.Length is < 1 or > MaxPeriodLength || !IsValid(items))
        {
            siteswap = null;
            return false;
        }

        siteswap = new Siteswap(items);
        return true;
    }

    private static bool IsValid(CyclicArray<int> items)
    {
        return items.EnumerateValues(1).All(value => value >= 0)
            && items
                .Enumerate(1)
                .Select(x => x.value)
                .Select((x, i) => (x + i) % items.Length)
                .ToHashSet()
                .Count == items.Length;
    }

    private static CyclicArray<int> ToUniqueRepresentation(CyclicArray<int> input)
    {
        var biggest = input.EnumerateValues(1).ToList();

        foreach (
            var list in Enumerable
                .Range(0, input.Length)
                .Select(input.Rotate)
                .Select(x => x.EnumerateValues(1).ToList())
        )
            if (biggest.CompareSequences(list) < 0)
                biggest = list;

        return biggest.ToCyclicArray();
    }

    private bool IsGroundState()
    {
        return HasNoRethrow();
    }

    private bool HasNoRethrow()
    {
        return !Items.Enumerate(1).Any(x => IsRethrowAt(x.position, x.value, NumberOfObjects()));
    }

    /// <summary>Whether this throw lands before the initial objects have all been thrown.</summary>
    public static bool IsRethrowAt(long position, long height, decimal objectCount) =>
        position + height < objectCount;

    public bool IsExcitedState()
    {
        return !IsGroundState();
    }

    public decimal NumberOfObjects()
    {
        return (decimal)Items.Enumerate(1).Average(x => x.value);
    }

    public override string ToString()
    {
        return string.Join("", Items.EnumerateValues(1).Select(Transform));
    }

    public static string Transform(int i)
    {
        return i switch
        {
            < 0 => throw new ArgumentException("Negative values are not allowed"),
            < 10 => $"{i}",
            _ => Convert.ToChar(i + 87).ToString(),
        };
    }

    public override int GetHashCode()
    {
        return ToString().GetHashCode();
    }

    public int Max()
    {
        return Items.EnumerateValues(1).Max();
    }

    public static CyclicArray<int> ToUniqueRepresentation(int[] input)
    {
        return ToUniqueRepresentation(input.ToCyclicArray());
    }

    public List<Orbit> GetOrbits()
    {
        return Orbit.CreateFrom(this).Where(x => x.HasBalls).ToList();
    }

    public List<Transition> PossibleTransitions(Siteswap to, int length, int? height = null)
    {
        return TransitionCalculator.CreateTransitions(this, to, length, height);
    }

    public Dictionary<State, List<Siteswap>> AllStates()
    {
        var period = BoundPeriodLength(Period.Value);
        var siteswaps = Enumerable.Range(0, period).Select(Rotate).ToList();
        var dictionary = new Dictionary<State, List<Siteswap>>();
        foreach (var siteswap in siteswaps)
        {
            if (dictionary.TryGetValue(siteswap.State, out var list))
                list.Add(siteswap);
            else
                dictionary[siteswap.State] = [siteswap];
        }

        return dictionary;
    }

    public Siteswap Rotate(int steps)
    {
        var period = Period.Value;
        if (period <= 1)
        {
            return this;
        }

        var normalized = ((steps % period) + period) % period;
        return normalized == 0 ? this : new Siteswap(Items.Rotate(normalized));
    }

    public LocalSiteswap GetLocalSiteswap(int juggler, int numberOfJugglers)
    {
        return new LocalSiteswap(this, juggler, numberOfJugglers);
    }

    public (Siteswap nSiteswap, Throw nThrow) Throw()
    {
        var nSiteswap = new Siteswap(Items.Rotate(1));
        return (nSiteswap, new Throw(State, nSiteswap.State, Items[0]));
    }

    public IEnumerable<Siteswap> GetHighJacks()
    {
        var numberOfJugglers = 2;
        if (Period.GetLocalPeriod(numberOfJugglers).Value % 2 == 0)
            yield break;

        var highJackPassingValue = Period.GetLocalPeriod(numberOfJugglers).Value + 2;

        var highJackablePassPositions = Items
            .Enumerate(1)
            .Where(item => item.value == highJackPassingValue)
            .Select((i, _) => i)
            .ToList();
        var generated = new HashSet<Siteswap>();

        foreach (var highJackablePassPosition in highJackablePassPositions)
        foreach (var i in Enumerable.Range(0, Period.GetLocalPeriod(numberOfJugglers).Value))
            if (
                TrySwap(
                    highJackablePassPosition.position,
                    highJackablePassPosition.position + i * numberOfJugglers + 1, // 1 should be 0...numberOfJugglers - 1 instead
                    out var highJack
                )
                && highJack is not null
                && !Equals(highJack)
                && generated.Add(highJack)
            )
                yield return highJack;
    }

    public Siteswap Swap(int x, int y)
    {
        if (TrySwap(x, y, out var result) && result is not null)
            return result;

        throw new ArgumentException("The swap does not produce a valid siteswap.");
    }

    private bool TrySwap(int x, int y, out Siteswap? result)
    {
        x = x % Period.Value;
        y = y % Period.Value;

        var items = Items.EnumerateValues(1).ToArray();
        (items[x], items[y]) = (items[y] + y - x, items[x] - (y - x));
        return TryCreate(items, out result);
    }

    public ImmutableList<PassOrSelf> GetPassOrSelf(int numberOfJuggler) =>
        Items
            .EnumerateValues(1)
            .Select(x => x % numberOfJuggler == 0 ? PassOrSelf.Self : PassOrSelf.Pass)
            .ToImmutableList();
}

/// <summary>
///     An interface is the order of catches of a siteswap e.g. 53 will be 35
/// </summary>
/// <param name="Items"></param>
public record Interface(ImmutableList<int> Items)
{
    public override string ToString()
    {
        return string.Join("", Items.Select(Siteswap.Transform));
    }

    public ImmutableList<PassOrSelf> GetPassOrSelf(int numberOfJuggler) =>
        Items
            .Select(x => x % numberOfJuggler == 0 ? PassOrSelf.Self : PassOrSelf.Pass)
            .ToImmutableList();
}

public enum PassOrSelf
{
    Pass,
    Self,
}
