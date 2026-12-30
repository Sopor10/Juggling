using System.Globalization;
using Siteswaps.Generator.Components.Feeding;
using Siteswaps.Generator.Core.Generator;

namespace Siteswaps.Generator.Components.SiteswapLab;

public sealed class PassingEditorState
{
    public const int MinPeople = 1;
    public const int MaxPeople = 8;

    private readonly List<PassingEditorPerson> _people = [];

    public PassingEditorState(int? maxThrowHeight = null)
    {
        MaxThrowHeight = ThrowHeightLimits.ClampMaximum(
            maxThrowHeight ?? ThrowHeightLimits.DefaultMaximum
        );
        var heights = ParseHeights("53143")
            .Select(height => Math.Min(height, MaxThrowHeight))
            .ToList();
        var period = heights.Count;
        var defaultHeight = DefaultHeight(2, MaxThrowHeight);

        _people.Add(
            new PassingEditorPerson(
                "A",
                0,
                heights.Select(height => new PassingEditorCell(height, 0)).ToList()
            )
        );
        _people.Add(
            new PassingEditorPerson(
                "B",
                1,
                Enumerable
                    .Range(0, period)
                    .Select(_ => new PassingEditorCell(defaultHeight, 1))
                    .ToList()
            )
        );
        _people.Add(
            new PassingEditorPerson(
                "C",
                1,
                Enumerable
                    .Range(0, period)
                    .Select(_ => new PassingEditorCell(defaultHeight, 2))
                    .ToList()
            )
        );
    }

    public PassingEditorState(string notation, int? maxThrowHeight = null)
    {
        MaxThrowHeight = ThrowHeightLimits.ClampMaximum(
            maxThrowHeight ?? ThrowHeightLimits.DefaultMaximum
        );
        var heights = ParseHeights(notation)
            .Select(height => Math.Min(height, MaxThrowHeight))
            .ToList();
        _people.Add(
            new PassingEditorPerson(
                "A",
                0,
                heights.Select(height => new PassingEditorCell(height, 0)).ToList()
            )
        );
    }

    public IReadOnlyList<PassingEditorPerson> People => _people;

    public int Period => _people[0].Cells.Count;

    public int PhaseCount => _people.Count;

    public int ActiveTimeZoneCount =>
        Math.Max(1, _people.Select(person => person.TimeZone).Distinct().Count());

    public bool ThrowsInitialized { get; private set; }

    public int MaxThrowHeight { get; private set; }

    public int HeightLimitViolationCount =>
        _people.SelectMany(person => person.Cells).Count(cell => cell.Height > MaxThrowHeight);

    public PassingTargetAdjustment? LastTargetAdjustment { get; private set; }

    public int SelectedPerson { get; private set; }

    public int SelectedBeat { get; private set; }

    public bool HasSelection { get; private set; }

    public int HeightPeriodStep => Period * ActiveTimeZoneCount;

    public PassingEditorLanding SelectedLanding => LandingFor(SelectedPerson, SelectedBeat);

    public double Average =>
        _people.SelectMany(person => person.Cells).Sum(cell => cell.Height)
        / (double)(Period * PhaseCount);

    public string AverageLabel => Average.ToString("0.##", CultureInfo.InvariantCulture);

    public IReadOnlyList<string> ConfigurationErrors
    {
        get
        {
            var errors = new List<string>();
            for (var person = 0; person < _people.Count; person++)
            {
                for (var beat = 0; beat < Period; beat++)
                {
                    var cell = _people[person].Cells[beat];
                    if (cell.TargetPerson is null)
                    {
                        errors.Add($"{_people[person].Name}, beat {beat + 1} has no target.");
                    }
                }
            }

            return errors;
        }
    }

    public IReadOnlySet<PassingLandingSlot> CollisionTargets =>
        AllLandings()
            .Where(landing => landing.TargetPerson is not null)
            .GroupBy(landing => new PassingLandingSlot(
                landing.TargetPerson.GetValueOrDefault(),
                landing.TargetBeat
            ))
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToHashSet();

    public IReadOnlySet<PassingLandingSlot> EmptyTargets
    {
        get
        {
            var occupied = AllLandings()
                .Where(landing => landing.TargetPerson is not null)
                .Select(landing => new PassingLandingSlot(
                    landing.TargetPerson.GetValueOrDefault(),
                    landing.TargetBeat
                ))
                .ToHashSet();
            return Enumerable
                .Range(0, _people.Count)
                .SelectMany(person =>
                    Enumerable.Range(0, Period).Select(beat => new PassingLandingSlot(person, beat))
                )
                .Where(slot => !occupied.Contains(slot))
                .ToHashSet();
        }
    }

    public bool IsValid =>
        HeightLimitViolationCount == 0
        && ConfigurationErrors.Count == 0
        && CollisionTargets.Count == 0
        && EmptyTargets.Count == 0;

    public int SuggestedClubCount =>
        (int)
            Math.Round(
                _people.SelectMany(person => person.Cells).Sum(cell => cell.Height)
                    / (double)(Period * ActiveTimeZoneCount),
                MidpointRounding.AwayFromZero
            );

    public int MaxClubCount => _people.Count * MaxThrowHeight / ActiveTimeZoneCount;

    public bool CanAutoSolveThrow(int person, int beat) =>
        _people[person].Cells[beat].Height == ToGlobalHeight(3);

    internal PassingThrowValue[][] CaptureThrows() =>
        _people
            .Select(person =>
                person
                    .Cells.Select(cell => new PassingThrowValue(cell.Height, cell.TargetPerson))
                    .ToArray()
            )
            .ToArray();

    internal void RestoreThrows(PassingThrowValue[][] values)
    {
        for (var person = 0; person < _people.Count; person++)
        {
            for (var beat = 0; beat < Period; beat++)
            {
                var cell = _people[person].MutableCells[beat];
                cell.Height = values[person][beat].Height;
                cell.TargetPerson = values[person][beat].TargetPerson;
            }
        }
        LastTargetAdjustment = null;
        ThrowsInitialized = true;
    }

    internal PassingEditorState CopyForSolver()
    {
        var copy = new PassingEditorState(MaxThrowHeight);
        copy._people.Clear();
        foreach (var person in _people)
            copy._people.Add(
                new(
                    person.Name,
                    person.TimeZone,
                    person
                        .Cells.Select(cell => new PassingEditorCell(cell.Height, cell.TargetPerson))
                        .ToList()
                )
            );
        copy.ThrowsInitialized = ThrowsInitialized;
        return copy;
    }

    /// <summary>Resolves collisions using only the allowed throws. The club count is optional.</summary>
    // The assignment and height allocation algorithms share a cost matrix.
#pragma warning disable S3776
    public bool TrySolveCollisions(
        IReadOnlySet<PassingThrowSlot> adjustable,
        int? clubCount = null,
        IReadOnlySet<int>? forbiddenHeights = null,
        int variation = 0
    )
    {
        ArgumentNullException.ThrowIfNull(adjustable);
        if (clubCount is < 0 || clubCount > MaxClubCount)
            return false;
        var landings = AllLandings();
        var occupied = new HashSet<PassingLandingSlot>();
        var pending = new List<PassingEditorLanding>();

        foreach (var landing in landings)
        {
            if (
                CanAutoSolveThrow(landing.SourcePerson, landing.SourceBeat)
                && adjustable.Contains(new(landing.SourcePerson, landing.SourceBeat))
            )
            {
                pending.Add(landing);
                continue;
            }

            if (
                forbiddenHeights?.Contains(landing.Height) == true
                || landing.TargetPerson is not { } target
                || !CanLandOnPerson(landing.SourcePerson, landing.Height, target)
                || !occupied.Add(new(target, landing.TargetBeat))
            )
                return false;
        }

        var slots = Enumerable
            .Range(0, _people.Count)
            .SelectMany(person =>
                Enumerable.Range(0, Period).Select(beat => new PassingLandingSlot(person, beat))
            )
            .Where(slot => !occupied.Contains(slot))
            .ToArray();
        if (pending.Count != slots.Length)
            return false;
        int? requiredHeight = clubCount * Period * ActiveTimeZoneCount;
        var fixedHeight =
            landings.Sum(landing => landing.Height) - pending.Sum(landing => landing.Height);
        if (pending.Count == 0)
            return requiredHeight is { } exact
                ? fixedHeight == exact
                : fixedHeight % (Period * ActiveTimeZoneCount) == 0;

        // Prefer keeping the partner, then the height, then smaller height changes.
        const long impossible = 1_000_000_000_000;
        var count = pending.Count;
        var random = variation == 0 ? null : new VariationNoise(variation);
        var heightWeight = (long)count * MaxThrowHeight + 1;
        var targetWeight = (count + 1L) * heightWeight + (long)count * MaxThrowHeight + 1;
        var costs = new long[count, count];
        var minimumHeights = new int[count, count];
        var maximumHeights = new int[count, count];
        var slotIndices = slots
            .Select((slot, index) => (slot, index))
            .ToDictionary(x => x.slot, x => x.index);
        for (var row = 0; row < count; row++)
        {
            for (var column = 0; column < count; column++)
            {
                costs[row, column] = impossible;
                minimumHeights[row, column] = int.MaxValue;
                maximumHeights[row, column] = -1;
            }
            var landing = pending[row];
            for (var height = 0; height <= MaxThrowHeight; height++)
            {
                if (forbiddenHeights?.Contains(height) == true)
                    continue;
                var beat = LandingBeatForHeight(landing.SourcePerson, landing.SourceBeat, height);
                foreach (
                    var target in AvailableTargetsFor(
                        landing.SourcePerson,
                        landing.SourceBeat,
                        height
                    )
                )
                {
                    if (!slotIndices.TryGetValue(new(target, beat), out var column))
                        continue;
                    minimumHeights[row, column] = Math.Min(minimumHeights[row, column], height);
                    maximumHeights[row, column] = Math.Max(maximumHeights[row, column], height);
                    var cost =
                        (target == landing.TargetPerson ? 0 : targetWeight)
                        + (height == landing.Height ? 0 : heightWeight)
                        + Math.Abs(height - landing.Height)
                        + (random?.Next((int)(heightWeight * 4 + 1)) ?? 0);
                    if (cost < costs[row, column])
                    {
                        costs[row, column] = cost;
                    }
                }
            }
        }

        var matching = MinimumCostAssignment(costs, impossible);
        if (matching is null)
            return false;

        var chosenHeights = AllocateHeights(
            new(
                matching,
                forbiddenHeights,
                new(minimumHeights, maximumHeights),
                pending,
                requiredHeight,
                fixedHeight,
                Period * ActiveTimeZoneCount,
                variation
            )
        );
        if (chosenHeights is null)
        {
            // Try assignments with the lowest and highest possible total heights.
            for (var direction = 0; direction < 2 && chosenHeights is null; direction++)
            {
                var alternativeCosts = AlternativeCosts(
                    count,
                    maximumHeights,
                    minimumHeights,
                    direction,
                    impossible
                );
                var alternative = MinimumCostAssignment(alternativeCosts, impossible);
                if (alternative is null)
                    continue;
                chosenHeights = AllocateHeights(
                    new(
                        alternative,
                        forbiddenHeights,
                        new(minimumHeights, maximumHeights),
                        pending,
                        requiredHeight,
                        fixedHeight,
                        Period * ActiveTimeZoneCount,
                        variation
                    )
                );
                if (chosenHeights is not null)
                    matching = alternative;
            }
        }
        if (chosenHeights is null)
            return false;

        for (var row = 0; row < count; row++)
        {
            var source = pending[row];
            var cell = _people[source.SourcePerson].MutableCells[source.SourceBeat];
            cell.Height = chosenHeights[row];
            cell.TargetPerson = slots[matching[row]].Person;
        }

        LastTargetAdjustment = null;
        return true;
    }

    private long[,] AlternativeCosts(
        int count,
        int[,] maximum,
        int[,] minimum,
        int direction,
        long impossible
    )
    {
        var costs = new long[count, count];
        for (var row = 0; row < count; row++)
        {
            for (var column = 0; column < count; column++)
            {
                if (maximum[row, column] < 0)
                    costs[row, column] = impossible;
                else if (direction == 0)
                    costs[row, column] = minimum[row, column];
                else
                    costs[row, column] = MaxThrowHeight - maximum[row, column];
            }
        }
        return costs;
    }

    private sealed record HeightBounds(int[,] Minimum, int[,] Maximum);

    private sealed record HeightAllocation(
        int[] assignment,
        IReadOnlySet<int>? forbiddenHeights,
        HeightBounds bounds,
        List<PassingEditorLanding> pending,
        int? requiredHeight,
        int fixedHeight,
        int cycle,
        int Variation
    );

    private static int[]? AllocateHeights(HeightAllocation allocation)
    {
        var (
            assignment,
            forbiddenHeights,
            bounds,
            pending,
            requiredHeight,
            fixedHeight,
            cycle,
            variation
        ) = allocation;
        var minimumHeights = bounds.Minimum;
        var maximumHeights = bounds.Maximum;
        var count = assignment.Length;
        var minimumTotal = Enumerable
            .Range(0, count)
            .Sum(row => minimumHeights[row, assignment[row]]);
        var difference = requiredHeight - fixedHeight - minimumTotal;
        if (difference is { } exact && (exact < 0 || exact % cycle != 0))
            return null;

        var units = difference is { } requested
            ? requested / cycle
            : Enumerable
                .Range(0, count)
                .Sum(row =>
                    (maximumHeights[row, assignment[row]] - minimumHeights[row, assignment[row]])
                    / cycle
                );
        var previous = Enumerable.Repeat(int.MaxValue, units + 1).ToArray();
        previous[0] = 0;
        var choices = new int[count, units + 1];
        var random = variation == 0 ? null : new VariationNoise(variation);
        var weight = count * 3 + 1;
        for (var row = 0; row < count; row++)
        {
            var next = Enumerable.Repeat(int.MaxValue, units + 1).ToArray();
            var minimum = minimumHeights[row, assignment[row]];
            var maximum = maximumHeights[row, assignment[row]];
            for (var height = minimum; height <= maximum; height += cycle)
            {
                if (forbiddenHeights?.Contains(height) == true)
                    continue;
                var increment = (height - minimum) / cycle;
                var heightCost = random is null
                    ? Math.Abs(height - pending[row].Height) * weight
                    : Math.Abs(height - pending[row].Height) * 2 + random.Next(cycle * 4 + 10);
                for (var total = increment; total <= units; total++)
                {
                    if (previous[total - increment] == int.MaxValue)
                        continue;
                    var cost = previous[total - increment] + heightCost;
                    if (cost < next[total])
                    {
                        next[total] = cost;
                        choices[row, total] = height + 1;
                    }
                }
            }
            previous = next;
        }
        if (requiredHeight is null)
        {
            var originalTotal = fixedHeight + pending.Sum(landing => landing.Height);
            units = Enumerable
                .Range(0, units + 1)
                .Where(total =>
                    previous[total] != int.MaxValue
                    && (fixedHeight + minimumTotal + total * cycle) % cycle == 0
                )
                .OrderBy(total =>
                    Math.Abs(fixedHeight + minimumTotal + total * cycle - originalTotal)
                )
                .ThenBy(total => previous[total])
                .DefaultIfEmpty(-1)
                .First();
        }
        if (units < 0 || previous[units] == int.MaxValue)
            return null;

        var result = new int[count];
        for (var row = count - 1; row >= 0; row--)
        {
            result[row] = choices[row, units] - 1;
            units -= (result[row] - minimumHeights[row, assignment[row]]) / cycle;
        }
        return result;
    }

    // Hungarian algorithm for a square matrix of source-to-landing costs.
    private static int[]? MinimumCostAssignment(long[,] costs, long impossible)
    {
        var count = costs.GetLength(0);
        var sourcePotential = new long[count + 1];
        var slotPotential = new long[count + 1];
        var sourceAtSlot = new int[count + 1];
        var previousSlot = new int[count + 1];

        for (var source = 1; source <= count; source++)
        {
            sourceAtSlot[0] = source;
            var slot = 0;
            var distance = Enumerable.Repeat(impossible, count + 1).ToArray();
            var visited = new bool[count + 1];
            do
            {
                visited[slot] = true;
                var currentSource = sourceAtSlot[slot];
                var delta = impossible;
                var nextSlot = 0;
                for (var candidate = 1; candidate <= count; candidate++)
                {
                    if (visited[candidate])
                        continue;
                    var cost =
                        costs[currentSource - 1, candidate - 1]
                        - sourcePotential[currentSource]
                        - slotPotential[candidate];
                    if (cost < distance[candidate])
                    {
                        distance[candidate] = cost;
                        previousSlot[candidate] = slot;
                    }
                    if (distance[candidate] < delta)
                    {
                        delta = distance[candidate];
                        nextSlot = candidate;
                    }
                }
                if (nextSlot == 0)
                    return null;
                for (var candidate = 0; candidate <= count; candidate++)
                {
                    if (visited[candidate])
                    {
                        sourcePotential[sourceAtSlot[candidate]] += delta;
                        slotPotential[candidate] -= delta;
                    }
                    else
                        distance[candidate] -= delta;
                }
                slot = nextSlot;
            } while (sourceAtSlot[slot] != 0);

            do
            {
                var previous = previousSlot[slot];
                sourceAtSlot[slot] = sourceAtSlot[previous];
                slot = previous;
            } while (slot != 0);
        }

        var result = new int[count];
        for (var slot = 1; slot <= count; slot++)
        {
            var source = sourceAtSlot[slot] - 1;
            if (costs[source, slot - 1] >= impossible)
                return null;
            result[source] = slot - 1;
        }
        return result;
    }

#pragma warning restore S3776

    public string Notation =>
        string.Join(
            " | ",
            _people.Select(
                (person, personIndex) =>
                    $"{person.Name}: {string.Join(" ", person.Cells.Select((cell, beat) => FormatCell(personIndex, beat, cell)))}"
            )
        );

    public string LocalNotationFor(int person) =>
        string.Join(
            " ",
            _people[person]
                .Cells.Select(cell =>
                    (cell.Height / (double)ActiveTimeZoneCount).ToString(
                        "0.##",
                        CultureInfo.InvariantCulture
                    )
                )
        );

    public void SelectCell(int person, int beat) => SetSelection(person, beat);

    public void ToggleCellSelection(int person, int beat)
    {
        person = Math.Clamp(person, 0, _people.Count - 1);
        beat = Math.Clamp(beat, 0, Period - 1);
        if (HasSelection && SelectedPerson == person && SelectedBeat == beat)
        {
            ClearSelection();
            return;
        }

        SetSelection(person, beat);
    }

    public void ClearSelection() => HasSelection = false;

    public void ApplyMaxThrowHeight(int maxThrowHeight)
    {
        MaxThrowHeight = ThrowHeightLimits.ClampMaximum(maxThrowHeight);
    }

    public void SetPersonCount(int count)
    {
        LastTargetAdjustment = null;
        count = Math.Clamp(count, MinPeople, MaxPeople);
        var previousCount = _people.Count;
        while (_people.Count < count)
        {
            var index = _people.Count;
            var defaultHeight = DefaultHeight(
                ProspectiveActiveTimeZoneCount(index),
                MaxThrowHeight
            );
            _people.Add(
                new PassingEditorPerson(
                    DefaultName(index),
                    index,
                    Enumerable
                        .Range(0, Period)
                        .Select(_ => new PassingEditorCell(defaultHeight, index))
                        .ToList()
                )
            );
        }

        while (_people.Count > count)
        {
            _people.RemoveAt(_people.Count - 1);
        }

        foreach (var person in _people)
        {
            person.TimeZone = Math.Clamp(person.TimeZone, 0, count - 1);
        }

        if (ThrowsInitialized && count > previousCount)
        {
            for (var person = previousCount; person < count; person++)
            {
                for (var beat = 0; beat < Period; beat++)
                {
                    InitializeLocalThreeCell(person, beat);
                }
            }
        }

        SelectedPerson = Math.Min(SelectedPerson, _people.Count - 1);
        NormalizeTargets();
    }

    public void CycleTimeZone(int person)
    {
        LastTargetAdjustment = null;
        person = Math.Clamp(person, 0, _people.Count - 1);
        var current = _people[person];
        current.TimeZone = (current.TimeZone + 1) % PhaseCount;
        NormalizeTargets();
    }

    internal void InitializeTimeZones(IReadOnlyList<int> timeZones)
    {
        ArgumentNullException.ThrowIfNull(timeZones);
        if (timeZones.Count != _people.Count)
        {
            throw new ArgumentException(
                "A time zone is required for every person.",
                nameof(timeZones)
            );
        }

        for (var person = 0; person < _people.Count; person++)
        {
            var timeZone = timeZones[person];
            if (timeZone < 0 || timeZone >= PhaseCount)
                throw new ArgumentOutOfRangeException(nameof(timeZones));

            _people[person].TimeZone = timeZone;
        }

        LastTargetAdjustment = null;
        NormalizeTargets();
    }

    public ClubHands StartingClubsFor(int person) =>
        StartingClubDistribution.ForPerson(this, person);

    public void Rotate(int steps)
    {
        if (steps == 0 || Period <= 1)
        {
            return;
        }

        LastTargetAdjustment = null;
        foreach (var person in _people)
        {
            RotateCellsInPlace(person.MutableCells, steps);
        }

        if (HasSelection)
        {
            var offset = PositiveModulo(steps, Period);
            SelectedBeat = PositiveModulo(SelectedBeat - offset, Period);
        }
    }

    public void SetHeight(int person, int beat, int height)
    {
        LastTargetAdjustment = null;
        var cell = _people[person].Cells[beat];
        cell.Height = Math.Clamp(height, 0, MaxThrowHeight);
        SetSelection(person, beat);
        NormalizeTarget(person, beat);
    }

    public void AdjustHeightByPeriod(int person, int beat, int direction)
    {
        if (direction == 0)
        {
            return;
        }

        var cell = _people[person].Cells[beat];
        SetHeight(person, beat, cell.Height + direction * HeightPeriodStep);
    }

    public int LandingBeatForHeight(int person, int beat, int height)
    {
        var source = _people[person];
        var elapsedPhases = source.TimeZone + height;
        return PositiveModulo(beat + elapsedPhases / ActiveTimeZoneCount, Period);
    }

    public bool SetTarget(int person, int beat, int targetPerson)
    {
        LastTargetAdjustment = null;
        if (
            person < 0
            || person >= _people.Count
            || beat < 0
            || beat >= Period
            || !CanLandOnPerson(person, _people[person].Cells[beat].Height, targetPerson)
        )
        {
            return false;
        }

        var cell = _people[person].Cells[beat];
        cell.TargetPerson = targetPerson;
        SetSelection(person, beat);
        return true;
    }

    public bool CycleTarget(int person, int beat)
    {
        if (person < 0 || person >= _people.Count || beat < 0 || beat >= Period)
        {
            return false;
        }

        var cell = _people[person].Cells[beat];
        var available = AvailableTargetsFor(person, beat, cell.Height);
        if (available.Count <= 1)
        {
            return false;
        }

        var current = cell.TargetPerson;
        var currentIndex = -1;
        if (current is int target)
        {
            for (var i = 0; i < available.Count; i++)
            {
                if (available[i] == target)
                {
                    currentIndex = i;
                    break;
                }
            }
        }
        var nextIndex = (currentIndex + 1) % available.Count;
        return SetTarget(person, beat, available[nextIndex]);
    }

    public bool CanSetTarget(int person, int beat, int targetPerson) =>
        CanLandOnPerson(person, _people[person].Cells[beat].Height, targetPerson);

    private bool CanLandOnPerson(int sourcePerson, int height, int targetPerson)
    {
        var landingTimeZone = PositiveModulo(
            _people[sourcePerson].TimeZone + height,
            ActiveTimeZoneCount
        );
        return targetPerson >= 0
            && targetPerson < _people.Count
            && _people[targetPerson].TimeZone == landingTimeZone;
    }

    public IReadOnlyList<int> AvailableTargetsFor(int sourcePerson, int sourceBeat, int height)
    {
        if (
            sourcePerson < 0
            || sourcePerson >= _people.Count
            || sourceBeat < 0
            || sourceBeat >= Period
        )
        {
            return [];
        }

        var landingTimeZone = PositiveModulo(
            _people[sourcePerson].TimeZone + height,
            ActiveTimeZoneCount
        );
        return _people
            .Select((person, index) => (person, index))
            .Where(item => item.person.TimeZone == landingTimeZone)
            .Select(item => item.index)
            .ToArray();
    }

    public int LandingTimeZoneFor(int person, int beat)
    {
        var source = _people[person];
        return PositiveModulo(source.TimeZone + source.Cells[beat].Height, ActiveTimeZoneCount);
    }

    public int TimelinePhaseFor(int person) => _people[person].TimeZone;

    public int ToGlobalHeight(int localHeight) => localHeight * ActiveTimeZoneCount;

    public void InitializeThrowsForFirstEntry()
    {
        if (ThrowsInitialized)
        {
            return;
        }

        for (var person = 0; person < _people.Count; person++)
        {
            for (var beat = 0; beat < Period; beat++)
            {
                InitializeLocalThreeCell(person, beat);
            }
        }

        ThrowsInitialized = true;
        LastTargetAdjustment = null;
    }

    public PassingEditorLanding LandingFor(int person, int beat)
    {
        var source = _people[person];
        var cell = source.Cells[beat];
        var targetBeat = LandingBeatFor(person, beat);
        return new PassingEditorLanding(
            person,
            beat,
            cell.TargetPerson,
            targetBeat,
            LandingTimeZoneFor(person, beat),
            cell.Height,
            cell.TargetPerson == person ? PassOrSelf.Self : PassOrSelf.Pass
        );
    }

    public IReadOnlyList<PassingEditorLanding> SourcesLandingAt(int person, int beat) =>
        AllLandings()
            .Where(landing => landing.TargetPerson == person && landing.TargetBeat == beat)
            .ToList();

    public void AddBeat()
    {
        if (Period >= Siteswap.MaxPeriodLength)
        {
            return;
        }

        for (var person = 0; person < _people.Count; person++)
        {
            _people[person]
                .MutableCells.Add(
                    new PassingEditorCell(
                        ThrowsInitialized
                            ? ToGlobalHeight(3)
                            : DefaultHeight(ActiveTimeZoneCount, MaxThrowHeight),
                        person
                    )
                );
        }

        SelectedBeat = Period - 1;
    }

    public void RemoveBeat()
    {
        if (Period <= 1)
        {
            return;
        }

        foreach (var person in _people)
        {
            person.MutableCells.RemoveAt(person.Cells.Count - 1);
        }

        SelectedBeat = Math.Min(SelectedBeat, Period - 1);
    }

    private void InitializeLocalThreeCell(int person, int beat)
    {
        var cell = _people[person].MutableCells[beat];
        cell.Height = ToGlobalHeight(3);
        var available = AvailableTargetsFor(person, beat, cell.Height);
        cell.TargetPerson = available.Contains(person)
            ? person
            : available.Select(target => (int?)target).FirstOrDefault();
    }

    private static PassingEditorPerson CreatePerson(
        string name,
        int timeZone,
        IReadOnlyList<int> heights,
        IReadOnlyList<int> targets
    ) =>
        new(
            name,
            timeZone,
            heights
                .Select((height, index) => new PassingEditorCell(height, targets[index]))
                .ToList()
        );

    private List<PassingEditorLanding> AllLandings() =>
        _people
            .SelectMany(
                (_, person) => Enumerable.Range(0, Period).Select(beat => LandingFor(person, beat))
            )
            .ToList();

    private void NormalizeTargets()
    {
        for (var person = 0; person < _people.Count; person++)
        {
            for (var beat = 0; beat < Period; beat++)
            {
                NormalizeTarget(person, beat);
            }
        }
    }

    private void NormalizeTarget(int person, int beat)
    {
        var cell = _people[person].Cells[beat];
        var available = AvailableTargetsFor(person, beat, cell.Height);
        if (cell.TargetPerson is { } target && available.Contains(target))
        {
            return;
        }

        var previousTarget = cell.TargetPerson;
        cell.TargetPerson = available.Select(target => (int?)target).FirstOrDefault();
        LastTargetAdjustment = new PassingTargetAdjustment(
            person,
            beat,
            previousTarget,
            cell.TargetPerson,
            LandingBeatFor(person, beat)
        );
    }

    private int LandingBeatFor(int person, int beat) =>
        LandingBeatForHeight(person, beat, _people[person].Cells[beat].Height);

    private void SetSelection(int person, int beat)
    {
        SelectedPerson = Math.Clamp(person, 0, _people.Count - 1);
        SelectedBeat = Math.Clamp(beat, 0, Period - 1);
        HasSelection = true;
    }

    private string FormatCell(int person, int beat, PassingEditorCell cell)
    {
        var height = HeightLabel(cell.Height);
        return cell.TargetPerson is { } target && target != person
            ? $"{height}p{_people[target].Name}"
            : height;
    }

    public static string HeightLabel(int height) =>
        height < 10
            ? height.ToString(CultureInfo.InvariantCulture)
            : ((char)('a' + height - 10)).ToString();

    private static List<int> ParseHeights(string notation)
    {
        if (
            string.IsNullOrWhiteSpace(notation)
            || notation.Length > Siteswap.MaxPeriodLength
            || notation.Any(character => !char.IsAsciiLetterOrDigit(character))
        )
        {
            return [5, 3, 1];
        }

        return notation
            .Select(char.ToLowerInvariant)
            .Select(character =>
                character is >= '0' and <= '9' ? character - '0' : character - 'a' + 10
            )
            .ToList();
    }

    private static string DefaultName(int index) =>
        index == 0 ? "A" : ((char)('A' + index)).ToString();

    private static int DefaultHeight(int phaseCount, int maxThrowHeight) =>
        Math.Min(maxThrowHeight, phaseCount * 3);

    private int ProspectiveActiveTimeZoneCount(int additionalTimeZone) =>
        Math.Max(
            1,
            _people.Select(person => person.TimeZone).Append(additionalTimeZone).Distinct().Count()
        );

    private static int PositiveModulo(int value, int modulus) =>
        (value % modulus + modulus) % modulus;

    private static void RotateCellsInPlace(List<PassingEditorCell> cells, int steps)
    {
        var period = cells.Count;
        if (period == 0 || steps % period == 0)
        {
            return;
        }

        var offset = PositiveModulo(steps, period);
        var copy = cells.ToArray();
        for (var i = 0; i < period; i++)
        {
            cells[i] = copy[(i + offset) % period];
        }
    }
}

public sealed class PassingEditorPerson(string name, int timeZone, List<PassingEditorCell> cells)
{
    public string Name { get; } = name;

    public int TimeZone { get; internal set; } = timeZone;

    public IReadOnlyList<PassingEditorCell> Cells => cells;

    internal List<PassingEditorCell> MutableCells => cells;
}

public sealed class PassingEditorCell(int height, int? targetPerson)
{
    public int Height { get; internal set; } = height;

    public int? TargetPerson { get; internal set; } = targetPerson;
}

public readonly record struct PassingLandingSlot(int Person, int Beat);

public readonly record struct PassingThrowSlot(int Person, int Beat);

internal readonly record struct PassingThrowValue(int Height, int? TargetPerson);

public sealed record PassingTargetAdjustment(
    int SourcePerson,
    int SourceBeat,
    int? PreviousTargetPerson,
    int? TargetPerson,
    int LandingBeat
);

public sealed record PassingEditorLanding(
    int SourcePerson,
    int SourceBeat,
    int? TargetPerson,
    int TargetBeat,
    int TargetTimeZone,
    int Height,
    PassOrSelf Kind
);
