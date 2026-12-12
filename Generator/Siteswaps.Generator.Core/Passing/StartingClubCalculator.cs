namespace Siteswaps.Generator.Core.Passing;

public readonly record struct ClubHands(int Left, int Right);

/// <summary>One person's cyclic throw heights and optional recipient indexes.</summary>
public sealed record PassingPersonPattern(
    int TimeZone,
    IReadOnlyList<int> Heights,
    IReadOnlyList<int?> TargetPeople
);

/// <summary>The minimum pattern data needed to calculate clubs at the start of a passing pattern.</summary>
public sealed record PassingPatternSnapshot(
    int Period,
    int ActiveTimeZoneCount,
    IReadOnlyList<PassingPersonPattern> People
);

/// <summary>Domain calculations for the number of clubs each hand holds at pattern start.</summary>
public static class StartingClubCalculator
{
    public static ClubHands ForJuggler(
        IReadOnlyList<int> heights,
        int juggler,
        int numberOfJugglers = 1
    )
    {
        ArgumentOutOfRangeException.ThrowIfNegative(juggler);
        ArgumentOutOfRangeException.ThrowIfLessThan(numberOfJugglers, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(juggler, numberOfJugglers);
        ArgumentNullException.ThrowIfNull(heights);

        if (heights.Count == 0)
        {
            return new ClubHands(0, 0);
        }

        var limbs = BuildLimbs(numberOfJugglers);
        var missing = (int)heights.Average(x => (double)x);
        var startLimbs = SimulateGlobalSiteswapStartLimbs(heights, limbs.Length, missing);

        var left = 0;
        var right = 0;
        for (var limb = 0; limb < limbs.Length; limb++)
        {
            if (limbs[limb].Juggler != juggler)
                continue;

            if (limbs[limb].IsRight)
                right += startLimbs[limb];
            else
                left += startLimbs[limb];
        }

        return new ClubHands(left, right);
    }

    public static ClubHands ForPerson(PassingPatternSnapshot pattern, int person)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        var starts = ComputeAllPersonStarts(pattern);
        if (starts.Length == 0)
            throw new ArgumentException(
                "The pattern must contain at least one person.",
                nameof(pattern)
            );
        return starts[Math.Clamp(person, 0, starts.Length - 1)];
    }

    private static ClubHands[] ComputeAllPersonStarts(PassingPatternSnapshot pattern)
    {
        var people = pattern.People;
        var personCount = people.Count;
        if (personCount == 0)
            return [];

        var period = pattern.Period;
        if (period <= 0)
            return people.Select(_ => new ClubHands(0, 0)).ToArray();

        var timeZoneCount = Math.Max(1, pattern.ActiveTimeZoneCount);
        var globalPeriod = period * timeZoneCount;
        var totalObjects = people.Sum(person => person.Heights.Sum()) / globalPeriod;
        var startLeft = new int[personCount];
        var startRight = new int[personCount];
        var landingScheduled = new HashSet<(int GlobalBeat, int Person, bool IsRight)>();

        var missing = totalObjects;
        var globalBeat = 0;
        while (missing > 0)
        {
            missing = ProcessGlobalBeat(
                people,
                period,
                timeZoneCount,
                globalBeat,
                missing,
                startLeft,
                startRight,
                landingScheduled
            );
            globalBeat++;
        }

        return Enumerable
            .Range(0, personCount)
            .Select(index => new ClubHands(startLeft[index], startRight[index]))
            .ToArray();
    }

    private static int ProcessGlobalBeat(
        IReadOnlyList<PassingPersonPattern> people,
        int period,
        int timeZoneCount,
        int globalBeat,
        int missing,
        int[] startLeft,
        int[] startRight,
        HashSet<(int GlobalBeat, int Person, bool IsRight)> landingScheduled
    )
    {
        var phase = globalBeat % timeZoneCount;
        var patternBeat = PositiveModulo(globalBeat / timeZoneCount, period);
        for (var personIndex = 0; personIndex < people.Count; personIndex++)
        {
            var person = people[personIndex];
            if (person.TimeZone != phase || patternBeat >= person.Heights.Count)
                continue;

            var height = person.Heights[patternBeat];
            if (height > 0)
            {
                missing = ProcessThrow(
                    person,
                    personIndex,
                    patternBeat,
                    height,
                    period,
                    timeZoneCount,
                    globalBeat,
                    missing,
                    startLeft,
                    startRight,
                    landingScheduled
                );
                if (missing == 0)
                    return missing;
            }
        }

        return missing;
    }

    private static int ProcessThrow(
        PassingPersonPattern person,
        int personIndex,
        int patternBeat,
        int height,
        int period,
        int timeZoneCount,
        int globalBeat,
        int missing,
        int[] startLeft,
        int[] startRight,
        HashSet<(int GlobalBeat, int Person, bool IsRight)> landingScheduled
    )
    {
        var isRight = patternBeat % 2 == 0;
        if (!landingScheduled.Contains((globalBeat, personIndex, isRight)))
        {
            if (isRight)
                startRight[personIndex]++;
            else
                startLeft[personIndex]++;
            missing--;
        }

        var elapsedPhases = person.TimeZone + height;
        var landingBeat = PositiveModulo(patternBeat + elapsedPhases / timeZoneCount, period);
        var landingTimeZone = PositiveModulo(elapsedPhases, timeZoneCount);
        var landingGlobalBeat = landingBeat * timeZoneCount + landingTimeZone;
        var landingIsRight = landingBeat % 2 == 0;
        var targetPerson =
            patternBeat < person.TargetPeople.Count
                ? person.TargetPeople[patternBeat] ?? personIndex
                : personIndex;
        landingScheduled.Add((landingGlobalBeat, targetPerson, landingIsRight));
        return missing;
    }

    private static int[] SimulateGlobalSiteswapStartLimbs(
        IReadOnlyList<int> heights,
        int limbCount,
        int missing
    )
    {
        var startLimbs = new int[limbCount];
        var hasProp = new HashSet<int>();
        var beat = 0;
        while (missing > 0)
        {
            var height = heights[beat % heights.Count];
            if (height > 0)
            {
                if (!hasProp.Contains(beat))
                {
                    startLimbs[beat % limbCount]++;
                    missing--;
                }
                hasProp.Add(beat + height);
            }
            beat++;
        }
        return startLimbs;
    }

    private static LimbAssignment[] BuildLimbs(int numberOfJugglers)
    {
        var limbs = new LimbAssignment[numberOfJugglers * 2];
        for (var index = 0; index < limbs.Length; index++)
        {
            var juggler = index % numberOfJugglers;
            var isRight = numberOfJugglers % 2 != 0 ? index % 2 == 0 : index < numberOfJugglers;
            limbs[index] = new LimbAssignment(juggler, isRight);
        }
        return limbs;
    }

    private static int PositiveModulo(int value, int modulus) =>
        (value % modulus + modulus) % modulus;

    private readonly record struct LimbAssignment(int Juggler, bool IsRight);
}
