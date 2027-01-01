using System.Security.Cryptography;
using Siteswaps.Generator.Components.Internal.EasyFilter;
using Siteswaps.Generator.Components.State;
using Siteswaps.Generator.Components.State.FilterTrees;
using Siteswaps.Generator.Components.WizardPage;

namespace Siteswaps.Generator.Components.SiteswapLab;

/// <summary>Enumerates collision-free patterns, checking filters on partial assignments.</summary>
internal static class PassingBacktrackingSolver
{
    private readonly record struct Choice(int Height, int Target, PassingLandingSlot Landing);

    private sealed record Variable(PassingThrowSlot Slot, Choice[] Choices);

    private sealed record SearchOptions(
        bool FromScratch,
        IReadOnlySet<int>? AllowedHeights,
        bool Randomize,
        PassingThrowRules? ThrowRules
    );

    /// <summary>A null result lets the caller yield to the UI during a long search.</summary>
#pragma warning disable S3776, SOP003
    public static IEnumerable<PassingThrowValue[][]?> Generate(
        PassingEditorState state,
        IReadOnlySet<PassingThrowSlot> adjustable,
        FilterNode? filters,
        bool fromScratch = false,
        IReadOnlySet<int>? allowedHeights = null,
        bool randomize = false,
        PassingThrowRules? throwRules = null
    )
    {
        filters = PassingSolverFilters.ExpandTablesForGeneration(filters, state);
        var options = new SearchOptions(fromScratch, allowedHeights, randomize, throwRules);
        foreach (var constraints in TableConstraints(filters, state))
        {
            foreach (var result in GenerateCore(state, adjustable, filters, options, constraints))
                yield return result;
        }
    }

    private static IEnumerable<PassingThrowValue[][]?> GenerateCore(
        PassingEditorState state,
        IReadOnlySet<PassingThrowSlot> adjustable,
        FilterNode? filters,
        SearchOptions options,
        Dictionary<PassingThrowSlot, (int Height, int Target)> tableSlots
    )
    {
        var (fromScratch, allowedHeights, randomize, throwRules) = options;
        var original = state.CaptureThrows();
        var values = original.Select(row => new PassingThrowValue?[row.Length]).ToArray();
        var occupied = new HashSet<PassingLandingSlot>();
        var variables = new List<Variable>();

        for (var person = 0; person < state.People.Count; person++)
        {
            for (var beat = 0; beat < state.Period; beat++)
            {
                var slot = new PassingThrowSlot(person, beat);
                var cell = original[person][beat];
                if (
                    adjustable.Contains(slot)
                    && (fromScratch || state.CanAutoSolveThrow(person, beat))
                )
                {
                    var choices = (
                        from height in Enumerable.Range(0, state.MaxThrowHeight + 1)
                        where allowedHeights is null || allowedHeights.Contains(height)
                        from target in state.AvailableTargetsFor(person, beat, height)
                        where
                            !tableSlots.TryGetValue(slot, out var constraint)
                            || (
                                (constraint.Height < 0 || constraint.Height == height)
                                && (constraint.Target < 0 || constraint.Target == target)
                            )
                        where
                            PassingThrowSelection.AllowsFeedeeRoute(
                                person,
                                target,
                                throwRules?.AllowFeedeePasses ?? true
                            )
                        where
                            throwRules is null
                            || PassingThrowSelection.Allows(
                                throwRules.Options,
                                person,
                                target,
                                height
                            )
                        where ChoiceAllowed(filters, person, target, height)
                        orderby ChangeRank(fromScratch, cell, height, target), TargetRank(
                            fromScratch,
                            cell,
                            target
                        ), HeightRank(fromScratch, cell, height), height, target
                        select new Choice(
                            height,
                            target,
                            new(target, state.LandingBeatForHeight(person, beat, height))
                        )
                    ).ToArray();
                    variables.Add(new(slot, choices));
                    continue;
                }

                if (
                    cell.TargetPerson is not { } fixedTarget
                    || (
                        tableSlots.TryGetValue(slot, out var constraint)
                        && (
                            (constraint.Height >= 0 && constraint.Height != cell.Height)
                            || (constraint.Target >= 0 && constraint.Target != fixedTarget)
                        )
                    )
                    || !state.AvailableTargetsFor(person, beat, cell.Height).Contains(fixedTarget)
                    || !occupied.Add(
                        new(fixedTarget, state.LandingBeatForHeight(person, beat, cell.Height))
                    )
                )
                    yield break;
                values[person][beat] = cell;
            }
        }

        // Fill the most constrained slots first.
        variables = variables
            .OrderBy(v => v.Choices.Length)
            .ThenBy(v => v.Slot.Beat)
            .ThenBy(v => v.Slot.Person)
            .ToList();
        var slotOrder = Enumerable
            .Range(0, state.Period)
            .SelectMany(beat =>
                Enumerable
                    .Range(0, state.People.Count)
                    .OrderBy(person => state.People[person].TimeZone)
                    .ThenBy(person => person)
                    .Select(person => new PassingThrowSlot(person, beat))
            )
            .ToArray();
        var cycle = state.Period * state.ActiveTimeZoneCount;
        var residues = ReachableResidues(variables, cycle);
        var fixedSum = values.SelectMany(row => row).Sum(v => v?.Height ?? 0);
        var nodes = 0;
        var initialValues = values.Select(row => row.ToArray()).ToArray();
        var initialOccupied = occupied.ToHashSet();
        while (true)
        {
            if (randomize)
                foreach (var variable in variables)
                    RandomNumberGenerator.Shuffle(variable.Choices.AsSpan());

            var found = false;
            foreach (var result in Search(0, fixedSum))
            {
                yield return result;
                if (randomize && result is not null)
                {
                    found = true;
                    break;
                }
            }
            if (!randomize || !found)
                yield break;

            // Start a fresh search after each random result.
            values = initialValues.Select(row => row.ToArray()).ToArray();
            occupied = initialOccupied.ToHashSet();
        }

        IEnumerable<PassingThrowValue[][]?> Search(int depth, int sum)
        {
            // Yield regularly so the caller can update the UI and enforce its time limit.
            nodes = (nodes + 1) % 1000;
            if (nodes == 0)
                yield return null;
            if (
                !residues[depth, (cycle - sum % cycle) % cycle]
                || !CanMatch(filters, values, state.Period, slotOrder)
            )
                yield break;
            if (depth == variables.Count)
            {
                var result = values
                    .Select(row =>
                        row.Select(v =>
                                v ?? throw new InvalidOperationException("Incomplete assignment.")
                            )
                            .ToArray()
                    )
                    .ToArray();
                state.RestoreThrows(result);
                if (PassingSolverFilters.Matches(filters, state))
                    yield return result;
                yield break;
            }

            var variable = variables[depth];
            foreach (var choice in variable.Choices)
            {
                if (!occupied.Add(choice.Landing))
                    continue;
                values[variable.Slot.Person][variable.Slot.Beat] = new(
                    choice.Height,
                    choice.Target
                );
                foreach (var result in Search(depth + 1, sum + choice.Height))
                    yield return result;
                values[variable.Slot.Person][variable.Slot.Beat] = null;
                occupied.Remove(choice.Landing);
            }
        }
    }
#pragma warning restore S3776, SOP003

    private static IEnumerable<EasyThrowTableFilter.TableFilter> RequiredTables(FilterNode? node) =>
        node switch
        {
            FilterLeaf leaf
                when WizardFilterTree.Unwrap(leaf.Filter)
                    is EasyThrowTableFilter.TableFilter table => [table],
            AndNode and => and.Children.SelectMany(RequiredTables),
            _ => [],
        };

    private static IEnumerable<
        Dictionary<PassingThrowSlot, (int Height, int Target)>
    > TableConstraints(FilterNode? filters, PassingEditorState state)
    {
        var tables = RequiredTables(filters).ToArray();
        var people = Enumerable
            .Range(0, state.People.Count)
            .OrderBy(person => state.People[person].TimeZone)
            .ThenBy(person => person)
            .ToArray();
        return ExpandTables(tables, people, state.Period, 0, new());
    }

    private static IEnumerable<Dictionary<PassingThrowSlot, (int Height, int Target)>> ExpandTables(
        EasyThrowTableFilter.TableFilter[] tables,
        int[] people,
        int period,
        int index,
        Dictionary<PassingThrowSlot, (int Height, int Target)> slots
    )
    {
        if (index == tables.Length)
        {
            yield return slots;
            yield break;
        }
        var table = tables[index];
        if (
            table.Heights.Length > period * people.Length
            || (table.Targets is { } targets && targets.Length != table.Heights.Length)
        )
            yield break;

        for (var rotation = 0; rotation < period; rotation++)
        {
            var next = new Dictionary<PassingThrowSlot, (int Height, int Target)>(slots);
            if (!TryAddTable(next, table, people, period, rotation))
                continue;
            foreach (var result in ExpandTables(tables, people, period, index + 1, next))
                yield return result;
        }
    }

    private static bool TryAddTable(
        Dictionary<PassingThrowSlot, (int Height, int Target)> slots,
        EasyThrowTableFilter.TableFilter table,
        int[] people,
        int period,
        int rotation
    )
    {
        for (var i = 0; i < table.Heights.Length; i++)
        {
            var height = table.Heights[i];
            var target = table.Targets?[i] ?? -1;
            if (height < 0 && target < 0)
                continue;
            var slot = new PassingThrowSlot(
                people[i % people.Length],
                (i / people.Length + rotation) % period
            );
            if (!TryAddConstraint(slots, slot, height, target))
                return false;
        }
        return true;
    }

    private static bool TryAddConstraint(
        Dictionary<PassingThrowSlot, (int Height, int Target)> slots,
        PassingThrowSlot slot,
        int height,
        int target
    )
    {
        var previous = slots.GetValueOrDefault(slot, (-1, -1));
        if (Conflicts(height, previous.Item1) || Conflicts(target, previous.Item2))
            return false;
        slots[slot] = (
            height >= 0 ? height : previous.Item1,
            target >= 0 ? target : previous.Item2
        );
        return true;
    }

    private static bool Conflicts(int value, int previous) =>
        value >= 0 && previous >= 0 && value != previous;

    private static int ChangeRank(
        bool fromScratch,
        PassingThrowValue cell,
        int height,
        int target
    ) => fromScratch || (height == cell.Height && target == cell.TargetPerson) ? 0 : 1;

    private static int TargetRank(bool fromScratch, PassingThrowValue cell, int target) =>
        fromScratch || target == cell.TargetPerson ? 0 : 1;

    private static int HeightRank(bool fromScratch, PassingThrowValue cell, int height) =>
        fromScratch ? height : Math.Abs(height - cell.Height);

    private static bool ChoiceAllowed(FilterNode? node, int source, int target, int height) =>
        node switch
        {
            AndNode and => and.Children.All(child => ChoiceAllowed(child, source, target, height)),
            OrNode or => or.Children.Any(child => ChoiceAllowed(child, source, target, height)),
            FilterLeaf leaf
                when WizardFilterTree.Unwrap(leaf.Filter)
                    is EasyNumberFilter.NumberFilter
                    {
                        Amount: 0,
                        Type: EasyNumberFilter.NumberFilterType.Exactly
                            or EasyNumberFilter.NumberFilterType.Maximum
                    } number => !Forbids(number, source, target, height),
            _ => true,
        };

    private static bool Forbids(
        EasyNumberFilter.NumberFilter filter,
        int source,
        int target,
        int height
    )
    {
        if (filter.JugglerIndex is { } person && person != source)
            return false;
        if ((filter.PassOnly || filter.Throw.Height == -2) && source == target)
            return false;
        if (
            filter.PassTargetIndex is { } destination
            && (source == target || destination != target)
        )
            return false;
        return filter.Throw.Height == -2 || filter.Throw.Height == height;
    }

    private static bool[,] ReachableResidues(List<Variable> variables, int cycle)
    {
        var reachable = new bool[variables.Count + 1, cycle];
        reachable[variables.Count, 0] = true;
        for (var depth = variables.Count - 1; depth >= 0; depth--)
        {
            var heights = variables[depth].Choices.Select(c => c.Height % cycle).Distinct();
            foreach (var height in heights)
                for (var residue = 0; residue < cycle; residue++)
                    if (reachable[depth + 1, residue])
                        reachable[depth, (height + residue) % cycle] = true;
        }
        return reachable;
    }

    private static bool CanMatch(
        FilterNode? node,
        PassingThrowValue?[][] values,
        int period,
        PassingThrowSlot[] slotOrder
    ) =>
        node switch
        {
            null => true,
            AndNode and => and.Children.All(child => CanMatch(child, values, period, slotOrder)),
            OrNode or => or.Children.Any(child => CanMatch(child, values, period, slotOrder)),
            FilterLeaf leaf => WizardFilterTree.Unwrap(leaf.Filter) switch
            {
                EasyNumberFilter.NumberFilter number => NumberCanMatch(number, values),
                EasyThrowTableFilter.TableFilter table => TableCanMatch(table, values, slotOrder),
                NewPatternFilterInformation pattern => PatternCanMatch(pattern, values, period),
                _ => true,
            },
            _ => true,
        };

    private static bool NumberCanMatch(
        EasyNumberFilter.NumberFilter filter,
        PassingThrowValue?[][] values
    )
    {
        if (filter.JugglerIndex is { } person && (person < 0 || person >= values.Length))
            return false;
        var cells = Enumerable
            .Range(0, values.Length)
            .Where(person => filter.JugglerIndex is null || filter.JugglerIndex == person)
            .Where(person => filter.PassTargetIndex != person)
            .SelectMany(person => values[person].Select(cell => (Person: person, Cell: cell)))
            .ToArray();
        var minimum = cells.Count(item =>
            item.Cell is { } cell && MatchesNumberCell(filter, cell, item.Person)
        );
        var maximum = minimum + cells.Count(item => item.Cell is null);
        return filter.Type switch
        {
            EasyNumberFilter.NumberFilterType.Exactly => minimum <= filter.Amount
                && maximum >= filter.Amount,
            EasyNumberFilter.NumberFilterType.Maximum => minimum <= filter.Amount,
            EasyNumberFilter.NumberFilterType.AtLeast => maximum >= filter.Amount,
            _ => false,
        };
    }

    private static bool MatchesNumberCell(
        EasyNumberFilter.NumberFilter filter,
        PassingThrowValue cell,
        int source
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

    private static bool TableCanMatch(
        EasyThrowTableFilter.TableFilter table,
        PassingThrowValue?[][] values,
        PassingThrowSlot[] slots
    )
    {
        if (table.Heights.Length > slots.Length || slots.Length == 0)
            return false;
        if (table.Targets is { } targets && targets.Length != table.Heights.Length)
            return false;
        var people = values.Length;
        var period = values[0].Length;
        return Enumerable
            .Range(0, period)
            .Any(offset =>
                Enumerable
                    .Range(0, table.Heights.Length)
                    .All(index =>
                        TableSlotCanMatch(
                            table,
                            index,
                            values,
                            slots[(index + offset * people) % slots.Length]
                        )
                    )
            );
    }

    private static bool TableSlotCanMatch(
        EasyThrowTableFilter.TableFilter table,
        int index,
        PassingThrowValue?[][] values,
        PassingThrowSlot slot
    )
    {
        if (values[slot.Person][slot.Beat] is not { } cell)
            return true;
        var height = table.Heights[index];
        var target = table.Targets?[index] ?? -1;
        return (height < 0 || cell.Height == height) && (target < 0 || cell.TargetPerson == target);
    }

    private static bool PatternCanMatch(
        NewPatternFilterInformation filter,
        PassingThrowValue?[][] values,
        int period
    )
    {
        var person = filter.PatternRotation.Value;
        // Older global patterns are checked on complete patterns.
        if (person < 0)
            return true;
        if (person >= values.Length || filter.Pattern.Count > period)
            return !filter.IsIncludePattern;

        var possible = false;
        var certain = false;
        for (var offset = 0; offset < period; offset++)
        {
            var (can, must) = PatternAtOffset(filter, values[person], person, period, offset);
            possible |= can;
            certain |= can && must;
        }
        return filter.IsIncludePattern ? possible : !certain;
    }

    private static (bool Can, bool Must) PatternAtOffset(
        NewPatternFilterInformation filter,
        PassingThrowValue?[] row,
        int person,
        int period,
        int offset
    )
    {
        var can = true;
        var must = true;
        for (var index = 0; index < filter.Pattern.Count; index++)
        {
            var height = filter.Pattern[index].Height;
            if (height == -1)
                continue;
            var cell = row[(index + offset) % period];
            if (cell is null)
                must = false;
            else if (!MatchesPatternCell(height, cell.Value, person))
                can = false;
        }
        return (can, must);
    }

    private static bool MatchesPatternCell(int height, PassingThrowValue cell, int person) =>
        height switch
        {
            -3 => cell.TargetPerson == person,
            -2 => cell.TargetPerson != person,
            _ => cell.Height == height,
        };
}
