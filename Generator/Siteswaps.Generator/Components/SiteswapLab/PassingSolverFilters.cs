using System.Collections.Immutable;
using Siteswaps.Generator.Components.Internal.EasyFilter;
using Siteswaps.Generator.Components.State;
using Siteswaps.Generator.Components.State.FilterTrees;
using Siteswaps.Generator.Components.WizardPage;
using Siteswaps.Generator.Core.Generator.Filter;

namespace Siteswaps.Generator.Components.SiteswapLab;

internal static class PassingSolverFilters
{
    public static Throw LocalThrow(int height, int scale)
    {
        var label = Feeding.FeedingThrowDisplay.Format(
            height,
            scale,
            Feeding.FeedingThrowDisplay.Mode.Local
        );
        var name = Feeding.FeedingThrowDisplay.Format(
            height,
            scale,
            Feeding.FeedingThrowDisplay.Mode.Name
        );
        return new Throw(name, height, label);
    }

    public static Throw DisplayThrow(int height, int scale, Feeding.FeedingThrowDisplay.Mode mode)
    {
        var local = LocalThrow(height, scale);
        return local with
        {
            DisplayValue = Feeding.FeedingThrowDisplay.Format(height, scale, mode),
        };
    }

    public static FilterNode? Relabel(
        FilterNode? node,
        int scale,
        Feeding.FeedingThrowDisplay.Mode mode
    ) => node is null ? null : RelabelNode(node, scale, mode);

    private static FilterNode RelabelNode(
        FilterNode node,
        int scale,
        Feeding.FeedingThrowDisplay.Mode mode
    ) =>
        node switch
        {
            AndNode andNode => new AndNode(
                andNode.Children.Select(child => RelabelNode(child, scale, mode)).ToImmutableList()
            ),
            OrNode orNode => new OrNode(
                orNode.Children.Select(child => RelabelNode(child, scale, mode)).ToImmutableList()
            ),
            FilterLeaf leaf when leaf.Filter is WizardIdentifiedFilter identified => new FilterLeaf(
                identified with
                {
                    Inner = RelabelFilter(identified.Inner, scale, mode),
                }
            ),
            _ => node,
        };

    private static IFilterInformation RelabelFilter(
        IFilterInformation filter,
        int scale,
        Feeding.FeedingThrowDisplay.Mode mode
    ) =>
        filter switch
        {
            EasyNumberFilter.NumberFilter number => number with
            {
                Throw = RelabelNumberThrow(number, scale, mode),
            },
            NewPatternFilterInformation pattern => pattern with
            {
                Pattern = pattern
                    .Pattern.Select(value =>
                        value.Height < 0 ? value : DisplayThrow(value.Height, scale, mode)
                    )
                    .ToList(),
            },
            _ => filter,
        };

    private static Throw RelabelNumberThrow(
        EasyNumberFilter.NumberFilter number,
        int scale,
        Feeding.FeedingThrowDisplay.Mode mode
    )
    {
        if (number.Throw.Height < 0)
            return number.Throw;
        var display = DisplayThrow(number.Throw.Height, scale, mode);
        if (number.PassOnly || number.PassTargetIndex is not null)
            return display with
            {
                Name = PassingThrowSelection.Name(number.Throw.Height, scale, isPass: true)
                    ?? display.DisplayValue,
            };
        return display;
    }

    public static bool Matches(FilterNode? node, PassingEditorState state) =>
        node switch
        {
            null => true,
            AndNode andNode => andNode.Children.All(child => Matches(child, state)),
            OrNode orNode => orNode.Children.Any(child => Matches(child, state)),
            FilterLeaf leaf => MatchesLeaf(WizardFilterTree.Unwrap(leaf.Filter), state),
            _ => false,
        };

    private static bool MatchesLeaf(IFilterInformation filter, PassingEditorState state) =>
        filter switch
        {
            EasyThrowTableFilter.TableFilter table => MatchesTable(table, state),
            EasyNumberFilter.NumberFilter number => MatchesNumber(number, state),
            NewPatternFilterInformation pattern => MatchesPattern(pattern, state),
            EasyStateFilter.StateFilter occupancy => MatchesState(occupancy, state),
            _ => false,
        };

    private static bool MatchesNumber(
        EasyNumberFilter.NumberFilter filter,
        PassingEditorState state
    )
    {
        if (filter.JugglerIndex is { } person && (person < 0 || person >= state.People.Count))
            return false;
        var count = state
            .People.Select((person, index) => (person, index))
            .Where(item => filter.JugglerIndex is null || item.index == filter.JugglerIndex)
            .SelectMany(item => item.person.Cells.Select(cell => (item.index, cell)))
            .Count(item => NumberMatches(filter, item.index, item.cell));
        return filter.Type switch
        {
            EasyNumberFilter.NumberFilterType.Exactly => count == filter.Amount,
            EasyNumberFilter.NumberFilterType.AtLeast => count >= filter.Amount,
            EasyNumberFilter.NumberFilterType.Maximum => count <= filter.Amount,
            _ => false,
        };
    }

    private static bool NumberMatches(
        EasyNumberFilter.NumberFilter filter,
        int source,
        PassingEditorCell cell
    )
    {
        if (filter.PassOnly && cell.TargetPerson == source)
            return false;
        if (filter.PassTargetIndex is { } destination)
            return cell.TargetPerson == destination
                && destination != source
                && (filter.Throw.Height == -2 || cell.Height == filter.Throw.Height);
        if (filter.Throw.Height != -2)
            return cell.Height == filter.Throw.Height;
        return cell.TargetPerson is { } target && target != source;
    }

    /// <summary>Builds temporary row filters and keeps the shared table rotation constraint.</summary>
    internal static FilterNode? ExpandTablesForGeneration(
        FilterNode? node,
        PassingEditorState state
    ) =>
        node switch
        {
            null => null,
            AndNode and => new AndNode(
                and.Children.Select(child =>
                        ExpandTablesForGeneration(child, state)
                        ?? throw new InvalidOperationException()
                    )
                    .ToImmutableList()
            ),
            OrNode or => new OrNode(
                or.Children.Select(child =>
                        ExpandTablesForGeneration(child, state)
                        ?? throw new InvalidOperationException()
                    )
                    .ToImmutableList()
            ),
            FilterLeaf leaf
                when WizardFilterTree.Unwrap(leaf.Filter)
                    is EasyThrowTableFilter.TableFilter table => ExpandTable(table, state),
            _ => node,
        };

    private static EasyThrowTableFilter.TableFilter ResolveTableTargets(
        EasyThrowTableFilter.TableFilter table,
        IReadOnlyList<int> timeZones
    )
    {
        if (table.Targets is { } targets && targets.Length != table.Heights.Length)
            return table;
        // Unselected targets use the same default as ThrowTableEditor: self when
        // possible, otherwise the first person in the destination time zone.
        var people = Enumerable
            .Range(0, timeZones.Count)
            .OrderBy(person => timeZones[person])
            .ThenBy(person => person)
            .ToArray();
        var phases = timeZones.Distinct().Order().ToArray();
        return table with
        {
            Targets = table
                .Heights.Select(
                    (height, index) =>
                    {
                        var target = table.Targets?[index] ?? -1;
                        if (target >= 0 || height < 0)
                            return target;
                        var source = people[index % people.Length];
                        var phase = phases[
                            (Array.IndexOf(phases, timeZones[source]) + height) % phases.Length
                        ];
                        return timeZones[source] == phase
                            ? source
                            : people.First(person => timeZones[person] == phase);
                    }
                )
                .ToArray(),
        };
    }

    private static FilterNode ExpandTable(
        EasyThrowTableFilter.TableFilter table,
        PassingEditorState state
    )
    {
        table = ResolveTableTargets(
            table,
            state.People.Select(person => person.TimeZone).ToArray()
        );
        if (table.Heights.Length > state.Period * state.People.Count)
            return new FilterLeaf(table);
        var people = Enumerable
            .Range(0, state.People.Count)
            .OrderBy(person => state.People[person].TimeZone)
            .ThenBy(person => person)
            .ToArray();
        var rows = new List<FilterNode>();
        for (var rank = 0; rank < people.Length; rank++)
        {
            var pattern = Enumerable
                .Range(0, state.Period)
                .Select(beat => beat * people.Length + rank)
                .Select(index => index < table.Heights.Length ? table.Heights[index] : -1)
                .Select(height =>
                    height < 0
                        ? Throw.Empty
                        : new Throw(
                            height.ToString(System.Globalization.CultureInfo.InvariantCulture),
                            height,
                            height.ToString(System.Globalization.CultureInfo.InvariantCulture)
                        )
                )
                .ToList();
            if (pattern.All(throwValue => throwValue.Height < 0))
                continue;
            rows.Add(
                new FilterLeaf(
                    new NewPatternFilterInformation(
                        pattern,
                        new PatternRotation(people[rank]),
                        true,
                        false
                    )
                )
            );
        }
        rows.Add(new FilterLeaf(table));
        return new AndNode(rows.ToImmutableList());
    }

    private static bool MatchesTable(
        EasyThrowTableFilter.TableFilter table,
        PassingEditorState state
    )
    {
        if (table.Heights.Length > state.Period * state.People.Count)
            return false;
        return TableRotation(
            table,
            state.CaptureThrows(),
            state.People.Select(p => p.TimeZone).ToArray()
        )
            is not null;
    }

    internal static int? TableRotation(
        EasyThrowTableFilter.TableFilter table,
        PassingThrowValue[][] values,
        IReadOnlyList<int> timeZones
    )
    {
        if (
            values.Length == 0
            || values[0].Length == 0
            || table.Heights.Length > values.Sum(row => row.Length)
            || (table.Targets is { } targets && targets.Length != table.Heights.Length)
        )
            return null;
        table = ResolveTableTargets(table, timeZones);
        var period = values[0].Length;
        var people = Enumerable
            .Range(0, values.Length)
            .OrderBy(person => timeZones[person])
            .ThenBy(person => person)
            .ToArray();
        for (var rotation = 0; rotation < period; rotation++)
        {
            var matches = true;
            for (var index = 0; index < table.Heights.Length; index++)
            {
                var person = people[index % people.Length];
                var beat = (index / people.Length + rotation) % period;
                var cell = values[person][beat];
                if (
                    (table.Heights[index] >= 0 && cell.Height != table.Heights[index])
                    || (
                        table.Targets is { } destinations
                        && destinations[index] >= 0
                        && cell.TargetPerson != destinations[index]
                    )
                )
                {
                    matches = false;
                    break;
                }
            }
            if (matches)
                return rotation;
        }
        return null;
    }

    private static bool MatchesPattern(NewPatternFilterInformation filter, PassingEditorState state)
    {
        var people = state.People.Count;
        var rotation = filter.PatternRotation.Value;
        var all = Enumerable
            .Range(0, state.Period)
            .SelectMany(beat =>
                Enumerable
                    .Range(0, people)
                    .OrderBy(person => state.People[person].TimeZone)
                    .ThenBy(person => person)
                    .Select(person => (person, beat))
            )
            .ToArray();
        var pattern = filter.Pattern;
        var matches = false;
        if (rotation is -3 or -2)
        {
            var rotations = rotation == -3 ? 1 : all.Length;
            matches =
                pattern.Count <= all.Length
                && Enumerable
                    .Range(0, rotations)
                    .Any(offset =>
                        pattern
                            .Select(
                                (value, index) =>
                                    MatchesThrow(value, all[(index + offset) % all.Length], state)
                            )
                            .All(match => match)
                    );
        }
        else
        {
            var candidates = rotation == -1 ? Enumerable.Range(0, people) : new[] { rotation };
            matches = candidates
                .Where(person => person >= 0 && person < people)
                .Any(person =>
                    pattern.Count <= state.Period
                    && Enumerable
                        .Range(0, state.Period)
                        .Any(offset =>
                            pattern
                                .Select(
                                    (value, beat) =>
                                        MatchesThrow(
                                            value,
                                            (person, (beat + offset) % state.Period),
                                            state
                                        )
                                )
                                .All(match => match)
                        )
                );
        }
        return filter.IsIncludePattern ? matches : !matches;
    }

    private static bool MatchesThrow(
        Throw value,
        (int Person, int Beat) source,
        PassingEditorState state
    )
    {
        var cell = state.People[source.Person].Cells[source.Beat];
        return value.Height switch
        {
            -1 => true,
            -2 => cell.TargetPerson is { } target && target != source.Person,
            -3 => cell.TargetPerson == source.Person,
            _ => cell.Height == value.Height,
        };
    }

    private static bool MatchesState(EasyStateFilter.StateFilter filter, PassingEditorState state)
    {
        if (filter.JugglerIndex is { } juggler)
            return MatchesLocalState(filter, state, juggler);
        var cycle = state.Period * state.ActiveTimeZoneCount;
        return Enumerable.Range(0, cycle).Any(start => MatchesStateAt(filter, state, start, cycle));
    }

    private static bool MatchesLocalState(
        EasyStateFilter.StateFilter filter,
        PassingEditorState state,
        int juggler
    )
    {
        if (juggler < 0 || juggler >= state.People.Count)
            return false;
        var scale = state.ActiveTimeZoneCount;
        var cycle = state.Period * scale;
        return Enumerable
            .Range(0, state.Period)
            .Any(beat => MatchesLocalStateAt(filter, state, juggler, beat, scale, cycle));
    }

    private static bool MatchesLocalStateAt(
        EasyStateFilter.StateFilter filter,
        PassingEditorState state,
        int juggler,
        int beat,
        int scale,
        int cycle
    )
    {
        var start = beat * scale + state.People[juggler].TimeZone;
        var occupied = new bool[filter.Items.Length];
        foreach (var person in state.People)
        {
            for (var sourceBeat = 0; sourceBeat < state.Period; sourceBeat++)
            {
                var cell = person.Cells[sourceBeat];
                if (cell.TargetPerson == juggler)
                    MarkLocalLandings(
                        occupied,
                        sourceBeat * scale + person.TimeZone,
                        cell.Height,
                        start,
                        cycle,
                        scale
                    );
            }
        }
        return StateMatches(filter, occupied);
    }

    private static void MarkLocalLandings(
        bool[] occupied,
        int source,
        int height,
        int start,
        int cycle,
        int scale
    )
    {
        var previous = source < start ? source : source - cycle;
        for (; previous + height >= start; previous -= cycle)
        {
            var offset = previous + height - start;
            if (offset >= 0 && offset % scale == 0 && offset / scale < occupied.Length)
                occupied[offset / scale] = true;
        }
    }

    private static bool StateMatches(EasyStateFilter.StateFilter filter, bool[] occupied) =>
        filter
            .Items.Select(
                (value, index) =>
                    value switch
                    {
                        StateValue.Occupied => occupied[index],
                        StateValue.Free => !occupied[index],
                        _ => true,
                    }
            )
            .All(match => match);

    private static bool MatchesStateAt(
        EasyStateFilter.StateFilter filter,
        PassingEditorState state,
        int start,
        int cycle
    )
    {
        var occupied = new bool[filter.Items.Length];
        foreach (var person in state.People)
        {
            for (var beat = 0; beat < state.Period; beat++)
            {
                var height = person.Cells[beat].Height;
                var source = beat * state.ActiveTimeZoneCount + person.TimeZone;
                MarkLandings(occupied, source, height, start, cycle);
            }
        }
        return filter
            .Items.Select(
                (value, index) =>
                    value switch
                    {
                        StateValue.Occupied => occupied[index],
                        StateValue.Free => !occupied[index],
                        _ => true,
                    }
            )
            .All(match => match);
    }

    private static void MarkLandings(bool[] occupied, int source, int height, int start, int cycle)
    {
        for (var previous = source - cycle; previous + height >= start; previous -= cycle)
        {
            if (previous >= start)
                continue;
            var landing = previous + height - start;
            if (landing >= 0 && landing < occupied.Length)
                occupied[landing] = true;
        }
    }

    public static HashSet<int> ForbiddenHeights(FilterNode? node) =>
        node switch
        {
            AndNode andNode => andNode.Children.SelectMany(ForbiddenHeights).ToHashSet(),
            OrNode orNode when orNode.Children.Count > 0 => orNode
                .Children.Select(ForbiddenHeights)
                .Aggregate((left, right) => left.Intersect(right).ToHashSet()),
            FilterLeaf leaf
                when WizardFilterTree.Unwrap(leaf.Filter)
                    is EasyNumberFilter.NumberFilter
                    {
                        JugglerIndex: null,
                        Amount: 0,
                        Type: EasyNumberFilter.NumberFilterType.Exactly
                            or EasyNumberFilter.NumberFilterType.Maximum
                    } number => [number.Throw.Height],
            _ => [],
        };
}
