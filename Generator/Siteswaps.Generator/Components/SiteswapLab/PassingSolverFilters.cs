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
            EasyThrowTableFilter.TableFilter table => table.Entries.All(entry =>
                state
                    .People.SelectMany(person => person.Cells)
                    .Count(cell => cell.Height == entry.Height) == entry.Count
            ),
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
