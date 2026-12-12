extern alias JifDetails;
using System.Runtime.ExceptionServices;

using FluentAssertions;

using FsCheck;
using Microsoft.FSharp.Core;
using Siteswaps.Generator.Components;
using Siteswaps.Generator.Components.SiteswapLab;
using Siteswaps.Generator.Core.Generator;
using CausalStartPropsCalculator = JifDetails::Siteswap.Details.CausalDiagram.CausalStartPropsCalculator;
using DetailSiteswap = JifDetails::Siteswap.Details.Siteswap;
using DiagramSet = JifDetails::Siteswap.Details.CausalDiagram.DiagramSet;
using DiagramThrow = JifDetails::Siteswap.Details.CausalDiagram.DiagramThrow;
using PassingDiagramBuilder = JifDetails::Siteswap.Details.CausalDiagram.PassingDiagramBuilder;
using SiteswapDiagramBuilder = JifDetails::Siteswap.Details.CausalDiagram.SiteswapDiagramBuilder;
using StartProps = JifDetails::Siteswap.Details.CausalDiagram.StartProps;

namespace Siteswaps.Generator.Test.Feeding;

[TestFixture]
public sealed class CausalStartPropsPropertyTests
{
    private static readonly int FeedingSampleCount = GetFeedingSampleCount();
    private static int CappedSiteswapInputCount;
    private static readonly string[] GeneratedSiteswaps = GenerateSiteswaps();

    // Both the validity check and comparison property consume this same generated corpus.
    private static readonly Dictionary<string, DetailSiteswap?> ParsedGeneratedSiteswaps =
        ParseGeneratedSiteswaps();

    [Test]
    public void Siteswap_lab_tolerates_patterns_with_a_fractional_prop_count()
    {
        SiteswapLabJifMapper.CalculateCausalStartProps(
            [0, 0],
            [
                (IReadOnlyList<int>)[3, 0],
                (IReadOnlyList<int>)[0, 0],
            ],
            [
                (IReadOnlyList<int>)[0, 0],
                (IReadOnlyList<int>)[1, 1],
            ]
        ).Should().BeEmpty();
    }
    private static readonly FeedingPattern[] GeneratedFeedingPatterns = Enumerable
        .Range(0, FeedingSampleCount)
        .Select(FeedingPattern.Create)
        .ToArray();
    private static readonly Arbitrary<FeedingPattern> FeedingPatternArbitrary =
        new DelegateArbitrary<FeedingPattern>(
            FsCheck.Fluent.Gen.Select(
                FsCheck.Fluent.Gen.Choose(0, int.MaxValue),
                FeedingPattern.Create
            )
        );

    private static int GetFeedingSampleCount() =>
        int.TryParse(
            Environment.GetEnvironmentVariable("JUGGLING_FEEDING_SAMPLE_COUNT"),
            out var count
        )
            ? count
            : 2_000;

    [Test]
    public void Siteswap_generator_supplies_valid_siteswap_inputs()
    {
        GeneratedSiteswaps.Should().NotBeEmpty();
        foreach (var notation in GeneratedSiteswaps)
            ParsedGeneratedSiteswaps[notation].Should().NotBeNull(notation);
        TestContext.Progress.WriteLine(
            $"Generated {GeneratedSiteswaps.Length} unique siteswaps; {CappedSiteswapInputCount} generator inputs reached the 2000-pattern cap."
        );
    }

    [Test]
    public void Random_feeding_generator_produces_valid_patterns_with_more_than_two_people()
    {
        var validCount = 0;
        for (var seed = 0; seed < 100; seed++)
        {
            var pattern = GeneratedFeedingPatterns[seed];
            pattern.PersonCount.Should().BeInRange(3, 5);
            pattern.State.IsValid.Should().BeTrue(pattern.ToString());
            var diagramPatternPeriod =
                pattern.Period % 2 == 0 ? pattern.Period : pattern.Period * 2;
            var activeSlots = pattern.State.People.Sum(person =>
                person.Cells.Count(cell => cell.Height > 0)
            );
            pattern
                .Diagram.Throws.Should()
                .HaveCount(activeSlots * (diagramPatternPeriod / pattern.Period));
            validCount++;
        }

        validCount.Should().Be(100);
    }

    [Test]
    public void Passing_diagram_maps_every_landing_to_the_requested_person_and_local_hand()
    {
        foreach (var pattern in GeneratedFeedingPatterns)
        {
            var seed = pattern.Seed;
            var zones = pattern
                .State.People.Select(person => person.TimeZone)
                .Distinct()
                .Order()
                .ToArray();
            var zoneIndexByTimeZone = zones
                .Select((timeZone, index) => (timeZone, index))
                .ToDictionary(item => item.timeZone, item => item.index);
            var zoneIndexByPerson = pattern
                .State.People.Select(person => zoneIndexByTimeZone[person.TimeZone])
                .ToArray();
            var throwHeights = pattern.ThrowHeights;
            var throwsByJugglerAndTime = pattern.Diagram.Throws.ToLookup(throwNode =>
                (throwNode.Hand.Person.Name, throwNode.Time)
            );
            var timeStretch = zones.Length;
            var diagramPeriod = pattern.Period % 2 == 0 ? pattern.Period : pattern.Period * 2;

            for (var person = 0; person < pattern.PersonCount; person++)
            {
                for (var beat = 0; beat < diagramPeriod; beat++)
                {
                    if (pattern.State.People[person].Cells[beat % pattern.Period].Height == 0)
                        continue;

                    var zone = zoneIndexByPerson[person];
                    var time = beat * timeStretch + zone;
                    var personName = ((char)('A' + person)).ToString();
                    var node = throwsByJugglerAndTime[(personName, time)].Single();
                    var cell = pattern.State.People[person].Cells[beat % pattern.Period];
                    var targetPerson = cell.TargetPerson
                        ?? throw new InvalidOperationException("Generated feed target is missing.");
                    var targetZone = zoneIndexByPerson[targetPerson];
                    var targetLocalBeat =
                        beat + (zone + throwHeights[node] - targetZone) / timeStretch;
                    var expectedHand = targetLocalBeat % 2 == 0 ? "R" : "L";
                    var actualTargetHand = pattern.Diagram.Hands[node.ToLimb!.Value];

                    var expectedPersonName = ((char)('A' + targetPerson)).ToString();
                    if (actualTargetHand.Person.Name != expectedPersonName)
                        NUnit.Framework.Assert.Fail(
                            $"seed {seed}, {person}/{beat} should land on its selected person"
                        );
                    if (actualTargetHand.Name != expectedHand)
                        NUnit.Framework.Assert.Fail(
                            $"seed {seed}, {person}/{beat} should land on the hand active at target local beat {targetLocalBeat}"
                        );
                }
            }
        }
    }

    [Test]
    public void Siteswap_distribution_algorithms_are_equal_for_generator_outputs()
    {
        CheckProperty(SiteSwapCase.Arbitrary, testCase =>
        {
            var siteswap = GetParsedGeneratedSiteswap(testCase.Notation);
            var diagram = SiteswapDiagramBuilder.Build(siteswap, numberOfJugglers: 1);
            var causal = CausalStartPropsCalculator.CalculateFromPeriodicCausalDiagram(diagram);
            return SameDistribution(diagram.StartProps, causal);
        });
    }

    [
        Test,
        Explicit(
            "Exploratory property: known counterexamples are expected while the algorithms differ."
        )
    ]
    public void Feeding_distribution_algorithms_are_equal_for_random_valid_patterns()
    {
        CheckProperty(FeedingPatternArbitrary, pattern =>
        {
            var causal = CausalStartPropsCalculator.CalculateFromPeriodicCausalDiagram(
                pattern.Diagram
            );
            var inventory = pattern
                .State.People.Select(
                    (person, index) => (person.Name, Props: pattern.State.StartingClubsFor(index))
                )
                .ToDictionary(
                    item => item.Name,
                    item => new StartProps(item.Props.Left, item.Props.Right),
                    StringComparer.Ordinal
                );
            return SameDistribution(inventory, causal);
        });
    }

    [Test]
    public void FsCheck_feeding_generator_produces_valid_patterns_with_feasible_causal_starts()
    {
        CheckProperty(FeedingPatternArbitrary, pattern =>
        {
            if (!pattern.State.IsValid)
                return false;

            var analysis = CausalStartPropsCalculator.AnalyzePeriodicCausalDiagram(pattern.Diagram);
            var throwHeights = pattern.ThrowHeights;
            return CanRun(
                pattern.Diagram,
                analysis.StartProps,
                analysis.FullPeriodMultiplier,
                throwHeights
            );
        });
    }

    [Test]
    public void Report_differences_found_in_representative_siteswaps_and_feeding_patterns()
    {
        var allSiteswapDifferences = new List<(string Notation, string Difference)>();
        var matchingSiteswaps = new List<string>();
        var siteswapDifferences = new string?[GeneratedSiteswaps.Length];
        var siteswapFailures = new ExceptionDispatchInfo?[GeneratedSiteswaps.Length];
        Parallel.For(
            0,
            GeneratedSiteswaps.Length,
            new ParallelOptions { MaxDegreeOfParallelism = 4 },
            index =>
            {
                try
                {
                    siteswapDifferences[index] = CompareSiteswap(GeneratedSiteswaps[index]);
                }
                catch (Exception exception)
                {
                    siteswapFailures[index] = ExceptionDispatchInfo.Capture(exception);
                }
            }
        );
        for (var index = 0; index < GeneratedSiteswaps.Length; index++)
        {
            siteswapFailures[index]?.Throw();
            var notation = GeneratedSiteswaps[index];
            var difference = siteswapDifferences[index];
            if (difference is null)
                matchingSiteswaps.Add(notation);
            else
                allSiteswapDifferences.Add((notation, difference));
        }
        var allFeedingDifferences = GeneratedFeedingPatterns
            .Select(pattern => (pattern.Seed, Pattern: pattern))
            .Select(item => (item.Seed, item.Pattern, Difference: CompareFeeding(item.Pattern)))
            .Where(item => item.Difference is not null)
            .ToArray();

        TestContext.Progress.WriteLine(
            $"Siteswap mismatches: {allSiteswapDifferences.Count}/{GeneratedSiteswaps.Length}; first 20:"
        );
        TestContext.Progress.WriteLine(
            $"Siteswap matches: {matchingSiteswaps.Count}/{GeneratedSiteswaps.Length}"
        );
        foreach (var item in allSiteswapDifferences.Take(20))
            TestContext.Progress.WriteLine($"  {item.Notation}: {item.Difference}");

        TestContext.Progress.WriteLine(
            $"Feeding mismatches: {allFeedingDifferences.Length}/{FeedingSampleCount} valid generated patterns; first 20:"
        );
        foreach (var item in allFeedingDifferences.Take(20))
            TestContext.Progress.WriteLine(
                $"  seed {item.Seed}: {item.Pattern}; {item.Difference}"
            );

        allSiteswapDifferences.Should().BeEmpty();
        allFeedingDifferences.Should().NotBeEmpty();
    }

    [Test]
    public void Causal_distribution_is_feasible_when_simulated_from_all_props_in_hands()
    {
        foreach (var pattern in GeneratedFeedingPatterns)
            AssertFeedingSimulation(pattern);
    }

    [Test]
    public void Causal_distribution_repairs_invalid_legacy_feeding_starts()
    {
        var failures = new List<(int Seed, string Pattern, string Legacy, string Causal)>();
        var physicallyValidDifferences =
            new List<(int Seed, string Pattern, string Legacy, string Causal)>();
        var naturalDistributionFailures =
            new List<(int Seed, string Pattern, string Natural, string Causal)>();
        var naturalDistributionDifferences =
            new List<(int Seed, string Pattern, string Natural, string Causal)>();
        var physicallyValidDifferenceCount = 0;
        var naturalDistributionFailureCount = 0;
        var naturalDistributionDifferenceCount = 0;
        var legacyCountErrors = 0;
        var legacySimulationFailures = 0;
        var legacyRuns = 0;
        var naturalRuns = 0;
        foreach (var pattern in GeneratedFeedingPatterns)
        {
            var seed = pattern.Seed;
            var analysis = pattern.CausalAnalysis;
            var throwHeights = pattern.ThrowHeights;
            var legacy = pattern
                .State.People.Select(
                    (person, index) => (person.Name, Props: pattern.State.StartingClubsFor(index))
                )
                .ToDictionary(
                    item => item.Name,
                    item => new StartProps(item.Props.Left, item.Props.Right),
                    StringComparer.Ordinal
                );
            var expectedProps = throwHeights.Values.Sum() / pattern.Diagram.StepCount;
            var natural = CausalStartPropsCalculator.CalculateWithNaturalRemainder(
                pattern.Diagram.Throws,
                pattern.Diagram.CausalArrows,
                pattern.Diagram.Jugglers,
                expectedProps
            );
            if (!CanRun(pattern.Diagram, natural, analysis.FullPeriodMultiplier, throwHeights))
            {
                naturalDistributionFailureCount++;
                if (naturalDistributionFailures.Count < 20)
                    naturalDistributionFailures.Add(
                        (seed, pattern.ToString(), Format(natural), Format(analysis.StartProps))
                    );
            }
            else
            {
                naturalRuns++;
                if (!SameDistribution(natural, analysis.StartProps))
                {
                    naturalDistributionDifferenceCount++;
                    if (naturalDistributionDifferences.Count < 20)
                        naturalDistributionDifferences.Add(
                            (seed, pattern.ToString(), Format(natural), Format(analysis.StartProps))
                        );
                }
            }

            var actualProps = legacy.Values.Sum(count => count.Left + count.Right);
            var hasCorrectPropCount = actualProps == expectedProps;
            var canRun =
                hasCorrectPropCount
                && CanRun(pattern.Diagram, legacy, analysis.FullPeriodMultiplier, throwHeights);
            if (!hasCorrectPropCount)
                legacyCountErrors++;
            else if (!canRun)
                legacySimulationFailures++;
            else
            {
                legacyRuns++;
                if (!SameDistribution(legacy, analysis.StartProps))
                {
                    physicallyValidDifferenceCount++;
                    if (physicallyValidDifferences.Count < 20)
                        physicallyValidDifferences.Add(
                            (seed, pattern.ToString(), Format(legacy), Format(analysis.StartProps))
                        );
                }
            }

            if (!canRun && failures.Count < 20)
                failures.Add(
                    (seed, pattern.ToString(), Format(legacy), Format(analysis.StartProps))
                );
        }

        TestContext.Progress.WriteLine(
            $"Legacy starts: {legacyCountErrors} wrong prop counts; {legacySimulationFailures} fail the physical simulation; {legacyRuns} pass (total {FeedingSampleCount} valid feeds)."
        );
        foreach (var failure in failures.Take(20))
            TestContext.Progress.WriteLine(
                $"  seed {failure.Seed}: {failure.Pattern}; legacy={failure.Legacy}; causal={failure.Causal}"
            );
        TestContext.Progress.WriteLine(
            $"Legacy distributions that differ but pass prop-count, no-shortage, and periodic-state checks: {physicallyValidDifferenceCount}"
        );
        foreach (var caseData in physicallyValidDifferences.Take(20))
            TestContext.Progress.WriteLine(
                $"  seed {caseData.Seed}: {caseData.Pattern}; legacy={caseData.Legacy}; causal={caseData.Causal}"
            );
        TestContext.Progress.WriteLine(
            $"Natural alphabetical distributions: {naturalRuns}/{FeedingSampleCount} pass physical simulation; {naturalDistributionFailureCount} fail; {naturalDistributionDifferenceCount} valid cases differ from causal path distribution."
        );
        foreach (var caseData in naturalDistributionFailures.Take(20))
            TestContext.Progress.WriteLine(
                $"  seed {caseData.Seed}: {caseData.Pattern}; natural={caseData.Natural}; causal={caseData.Causal}"
            );
        foreach (var caseData in naturalDistributionDifferences.Take(20))
            TestContext.Progress.WriteLine(
                $"  valid seed {caseData.Seed}: {caseData.Pattern}; natural={caseData.Natural}; causal={caseData.Causal}"
            );
        failures.Should().NotBeEmpty();
    }

    [Test]
    public void Causal_path_phase_is_needed_when_a_feed_has_a_closed_prop_cycle()
    {
        /// Seed 1 is a 3-person, period-2 valid feed whose positive throws form one
        /// closed causal prop path: A/R -> B/R -> C/L -> A/R.
        var pattern = GeneratedFeedingPatterns[1];
        pattern.State.IsValid.Should().BeTrue();
        var analysis = pattern.CausalAnalysis;
        analysis
            .StartProps.Should()
            .BeEquivalentTo(
                new Dictionary<string, StartProps>
                {
                    ["A"] = new(Left: 0, Right: 1),
                    ["B"] = new(Left: 0, Right: 0),
                    ["C"] = new(Left: 0, Right: 0),
                }
            );
        pattern.Diagram.StartProps.Should().BeEquivalentTo(analysis.StartProps);
        SiteswapLabJifMapper
            .CalculateCausalStartProps(
                pattern.State.People.Select(person => person.TimeZone).ToArray(),
                pattern
                    .State.People.Select(person =>
                        (IReadOnlyList<int>)person.Cells.Select(cell => cell.Height).ToArray()
                    )
                    .ToArray(),
                pattern
                    .State.People.Select(
                        (person, index) =>
                            (IReadOnlyList<int>)
                                person.Cells.Select(cell => cell.TargetPerson ?? index).ToArray()
                    )
                    .ToArray()
            )
            .Should()
            .BeEquivalentTo(analysis.StartProps);

        var totalProps = pattern.ThrowHeights.Values.Sum() / pattern.Diagram.StepCount;
        var throwHeights = pattern.ThrowHeights;
        var alphabeticalRemainder = CausalStartPropsCalculator.CalculateWithNaturalRemainder(
            pattern.Diagram.Throws,
            pattern.Diagram.CausalArrows,
            pattern.Diagram.Jugglers,
            totalProps
        );
        alphabeticalRemainder
            .Should()
            .BeEquivalentTo(
                new Dictionary<string, StartProps>
                {
                    ["A"] = new(Left: 0, Right: 0),
                    ["B"] = new(Left: 0, Right: 1),
                    ["C"] = new(Left: 1, Right: 0),
                }
            );
        CanRun(
                pattern.Diagram,
                alphabeticalRemainder.ToDictionary(
                    pair => pair.Key,
                    pair => pair.Value,
                    StringComparer.Ordinal
                ),
                analysis.FullPeriodMultiplier,
                throwHeights
            )
            .Should()
            .BeFalse("the first scheduled throw is A/R at time zero");
        CanRun(
                pattern.Diagram,
                analysis.StartProps.ToDictionary(
                    pair => pair.Key,
                    pair => pair.Value,
                    StringComparer.Ordinal
                ),
                analysis.FullPeriodMultiplier,
                throwHeights
            )
            .Should()
            .BeTrue("the causal cycle's phase determines which hand holds the club at start");
    }

    [Test]
    public void Siteswap_lab_start_props_are_unavailable_for_incompatible_landing_phases()
    {
        var timeZones = new[] { 0, 1 };
        IReadOnlyList<int>[] heights =
        [
            [3],
            [3],
        ];
        IReadOnlyList<int>[] targets =
        [
            [0],
            [1],
        ];

        SiteswapLabJifMapper
            .CalculateCausalStartProps(timeZones, heights, targets)
            .Should()
            .BeEmpty();
    }

    private static void AssertFeedingSimulation(FeedingPattern pattern)
    {
        var seed = pattern.Seed;
        var throwHeights = pattern.ThrowHeights;
        var analysis = pattern.CausalAnalysis;
        var distribution = analysis.StartProps;
        var heightSum = throwHeights.Values.Sum();
        (heightSum % pattern.Diagram.StepCount)
            .Should()
            .Be(0, $"seed {seed} should have an integral prop count");
        var expectedProps = heightSum / pattern.Diagram.StepCount;
        distribution.Values.Sum(count => count.Left + count.Right).Should().Be(expectedProps);

        var inventory = new Dictionary<(string Juggler, string Hand), int>();
        foreach (var hand in pattern.Diagram.Hands)
        {
            var props = distribution[hand.Person.Name];
            inventory[(hand.Person.Name, hand.Name)] = hand.Name == "L" ? props.Left : props.Right;
        }
        var throwsByTime = pattern
            .Diagram.Throws.Where(node => throwHeights[node] > 0)
            .GroupBy(node => node.Time)
            .ToDictionary(
                group => group.Key,
                group =>
                    group.OrderBy(node => node.Hand.Person.Name, StringComparer.Ordinal).ToArray()
            );
        var arrivalsByTime = new Dictionary<int, Dictionary<(string Juggler, string Hand), int>>();
        var period = pattern.Diagram.StepCount;
        var maxHeight = throwHeights.Values.Max();
        var fullPeriod = period * analysis.FullPeriodMultiplier;
        var seedTime = decimal.ToInt32(analysis.SeedingCompletionTime);
        var horizon = seedTime + fullPeriod + maxHeight;
        SimulationSnapshot? stateAfterSeeding = null;
        for (var time = 0; time < horizon; time++)
        {
            if (arrivalsByTime.Remove(time, out var dueArrivals))
            {
                foreach (var arrival in dueArrivals)
                    inventory[arrival.Key] =
                        inventory.GetValueOrDefault(arrival.Key) + arrival.Value;
            }

            var phase = (decimal)(time % period);
            if (throwsByTime.TryGetValue(phase, out var events))
            {
                foreach (var throwNode in events)
                {
                    var source = (throwNode.Hand.Person.Name, throwNode.Hand.Name);
                    var propsBeforeThrow = inventory.GetValueOrDefault(source);
                    if (propsBeforeThrow <= 0)
                        propsBeforeThrow
                            .Should()
                            .BeGreaterThan(
                                0,
                                $"seed {seed}, at time {time}, before throw {throwNode.Hand.Person.Name}/{throwNode.Hand.Name}"
                            );
                    inventory[source] = propsBeforeThrow - 1;

                    var targetHand = pattern.Diagram.Hands[throwNode.ToLimb!.Value];
                    var landingTime = time + throwHeights[throwNode];
                    if (!arrivalsByTime.TryGetValue(landingTime, out var arrivalsAtLanding))
                    {
                        arrivalsAtLanding = [];
                        arrivalsByTime.Add(landingTime, arrivalsAtLanding);
                    }
                    var landingHand = (targetHand.Person.Name, targetHand.Name);
                    arrivalsAtLanding[landingHand] =
                        arrivalsAtLanding.GetValueOrDefault(landingHand) + 1;
                }
            }

            if (time == seedTime)
                stateAfterSeeding = Snapshot(time, inventory, arrivalsByTime);
            if (time == seedTime + fullPeriod)
            {
                if (!SameSnapshot(stateAfterSeeding, inventory, arrivalsByTime, time))
                {
                    var repeatedState = Snapshot(time, inventory, arrivalsByTime);
                    repeatedState
                        .Should()
                        .BeEquivalentTo(
                            stateAfterSeeding,
                            $"seed {seed}, {pattern}, start={Format(distribution)}, multiplier={analysis.FullPeriodMultiplier}, state should repeat after every prop orbit has been seeded"
                        );
                }
            }
        }
    }

    private static bool CanRun(
        DiagramSet diagram,
        IReadOnlyDictionary<string, StartProps> startProps,
        int periodMultiplier,
        IReadOnlyDictionary<DiagramThrow, int> throwHeights
    )
    {
        var totalHeight = throwHeights.Values.Sum();
        if (
            totalHeight % diagram.StepCount != 0
            || startProps.Values.Sum(count => count.Left + count.Right)
                != totalHeight / diagram.StepCount
        )
            return false;

        var inventory = new Dictionary<(string Juggler, string Hand), int>();
        foreach (var hand in diagram.Hands)
        {
            var props = startProps[hand.Person.Name];
            inventory[(hand.Person.Name, hand.Name)] = hand.Name == "L" ? props.Left : props.Right;
        }

        var arrivalsByTime = new Dictionary<int, Dictionary<(string Juggler, string Hand), int>>();
        var throwsByTime = diagram
            .Throws.Where(node => throwHeights[node] > 0)
            .GroupBy(node => node.Time)
            .ToDictionary(group => group.Key, group => group.ToArray());
        var period = diagram.StepCount;
        var maxHeight = throwHeights.Values.Max();
        var horizon = period * (periodMultiplier + 2) + maxHeight;
        var warmup = period + maxHeight;
        var fullPeriod = period * periodMultiplier;
        SimulationSnapshot? firstPeriodicState = null;
        SimulationSnapshot? repeatedPeriodicState = null;
        for (var time = 0; time < horizon; time++)
        {
            if (arrivalsByTime.Remove(time, out var dueArrivals))
            {
                foreach (var arrival in dueArrivals)
                    inventory[arrival.Key] =
                        inventory.GetValueOrDefault(arrival.Key) + arrival.Value;
            }

            if (throwsByTime.TryGetValue(time % period, out var events))
            {
                foreach (var throwNode in events)
                {
                    var source = (throwNode.Hand.Person.Name, throwNode.Hand.Name);
                    if (inventory.GetValueOrDefault(source) <= 0)
                        return false;
                    inventory[source]--;

                    var targetHand = diagram.Hands[throwNode.ToLimb!.Value];
                    var arrivalTime = time + throwHeights[throwNode];
                    if (!arrivalsByTime.TryGetValue(arrivalTime, out var arrivalsAtTime))
                    {
                        arrivalsAtTime = [];
                        arrivalsByTime.Add(arrivalTime, arrivalsAtTime);
                    }
                    var arrivalHand = (targetHand.Person.Name, targetHand.Name);
                    arrivalsAtTime[arrivalHand] = arrivalsAtTime.GetValueOrDefault(arrivalHand) + 1;
                }
            }

            if (time == warmup)
                firstPeriodicState = Snapshot(time, inventory, arrivalsByTime);
            if (time == warmup + fullPeriod)
                repeatedPeriodicState = Snapshot(time, inventory, arrivalsByTime);
        }

        return firstPeriodicState is not null
            && repeatedPeriodicState is not null
            && SameEntries(firstPeriodicState.Inventory, repeatedPeriodicState.Inventory)
            && SameEntries(firstPeriodicState.InFlight, repeatedPeriodicState.InFlight);
    }

    private static bool SameEntries<TKey>(Dictionary<TKey, int> left, Dictionary<TKey, int> right)
        where TKey : notnull =>
        left.Count == right.Count
        && left.All(pair => right.TryGetValue(pair.Key, out var value) && value == pair.Value);

    private static bool SameSnapshot(
        SimulationSnapshot? expected,
        Dictionary<(string Juggler, string Hand), int> inventory,
        Dictionary<int, Dictionary<(string Juggler, string Hand), int>> arrivalsByTime,
        int time
    )
    {
        if (expected is null || !SameEntries(expected.Inventory, inventory))
            return false;

        var currentInFlightEntryCount = 0;
        foreach (var (arrivalTime, arrivals) in arrivalsByTime)
        {
            if (arrivalTime > time)
                currentInFlightEntryCount += arrivals.Count;
        }

        if (currentInFlightEntryCount != expected.InFlight.Count)
            return false;

        foreach (var (flight, count) in expected.InFlight)
        {
            var arrivalTime = (long)time + flight.TimeUntilLanding;
            if (
                arrivalTime < int.MinValue
                || arrivalTime > int.MaxValue
                || !arrivalsByTime.TryGetValue((int)arrivalTime, out var arrivals)
                || !arrivals.TryGetValue((flight.Juggler, flight.Hand), out var actualCount)
                || actualCount != count
            )
            {
                return false;
            }
        }

        return true;
    }

    private static string[] GenerateSiteswaps()
    {
        var siteswaps = new HashSet<string>(StringComparer.Ordinal);
        for (var period = 1; period <= 6; period++)
        {
            for (var objects = 0; objects <= Math.Min(8, period * 10); objects++)
            {
                var input = new SiteswapGeneratorInput(period, objects, 0, 10)
                {
                    StopCriteria = new StopCriteria(TimeSpan.FromSeconds(1), 2000),
                };
                var generatedCount = 0;
                foreach (var siteswap in new SiteswapGenerator(input).Generate())
                {
                    siteswaps.Add(siteswap.ToString());
                    generatedCount++;
                }
                if (generatedCount == 2000)
                    CappedSiteswapInputCount++;
            }
        }

        return siteswaps.Order(StringComparer.Ordinal).ToArray();
    }

    private static Dictionary<string, DetailSiteswap?> ParseGeneratedSiteswaps()
    {
        var parsedSiteswaps = new Dictionary<string, DetailSiteswap?>(StringComparer.Ordinal);
        foreach (var notation in GeneratedSiteswaps)
        {
            DetailSiteswap.TryCreate(notation, out var siteswap);
            parsedSiteswaps.Add(notation, siteswap);
        }

        return parsedSiteswaps;
    }

    private static DetailSiteswap GetParsedGeneratedSiteswap(string notation) =>
        ParsedGeneratedSiteswaps[notation]
        ?? throw new InvalidOperationException($"Generated siteswap {notation} did not parse.");

    private static bool SameDistribution(
        IReadOnlyDictionary<string, StartProps> expected,
        System.Collections.Immutable.ImmutableDictionary<string, StartProps> actual
    ) =>
        expected.Count == actual.Count
        && expected.All(pair => actual.TryGetValue(pair.Key, out var value) && pair.Value == value);

    private static void CheckProperty<T>(Arbitrary<T> arbitrary, Func<T, bool> property)
    {
        var fsCheckProperty = FsCheck.FSharp.Prop.ForAll(
            arbitrary,
            FuncConvert.ToFSharpFunc(new Converter<T, bool>(property))
        );
        Check.One(Config.QuickThrowOnFailure, fsCheckProperty);
    }

    private static string? CompareSiteswap(string notation)
    {
        var diagram = SiteswapDiagramBuilder.Build(
            GetParsedGeneratedSiteswap(notation),
            numberOfJugglers: 1
        );
        var causal = CausalStartPropsCalculator.CalculateFromPeriodicCausalDiagram(diagram);
        return SameDistribution(diagram.StartProps, causal)
            ? null
            : $"legacy={Format(diagram.StartProps)}, causal={Format(causal)}";
    }

    private static string? CompareFeeding(FeedingPattern pattern)
    {
        var causal = pattern.Diagram.StartProps;
        var inventory = pattern
            .State.People.Select(
                (person, index) => (person.Name, Props: pattern.State.StartingClubsFor(index))
            )
            .ToDictionary(
                item => item.Name,
                item => new StartProps(item.Props.Left, item.Props.Right),
                StringComparer.Ordinal
            );
        return SameDistribution(inventory, causal)
            ? null
            : $"legacy={Format(inventory)}, causal={Format(causal)}";
    }

    private static string Format(IReadOnlyDictionary<string, StartProps> distribution) =>
        string.Join(
            ", ",
            distribution
                .OrderBy(pair => pair.Key)
                .Select(pair => $"{pair.Key}:{pair.Value.Left}/{pair.Value.Right}")
        );

    private static SimulationSnapshot Snapshot(
        int time,
        IReadOnlyDictionary<(string Juggler, string Hand), int> inventory,
        IReadOnlyDictionary<int, Dictionary<(string Juggler, string Hand), int>> arrivalsByTime
    )
    {
        var inFlight = new Dictionary<(int TimeUntilLanding, string Juggler, string Hand), int>();
        foreach (var (arrivalTime, arrivals) in arrivalsByTime)
        {
            if (arrivalTime <= time)
                continue;

            foreach (var arrival in arrivals)
                inFlight[(arrivalTime - time, arrival.Key.Juggler, arrival.Key.Hand)] =
                    arrival.Value;
        }

        return new(inventory.ToDictionary(pair => pair.Key, pair => pair.Value), inFlight);
    }

    private sealed record SimulationSnapshot(
        Dictionary<(string Juggler, string Hand), int> Inventory,
        Dictionary<(int TimeUntilLanding, string Juggler, string Hand), int> InFlight
    );

    private sealed class DelegateArbitrary<T>(Gen<T> generator) : Arbitrary<T>
    {
        public override Gen<T> Generator => generator;

        public override IEnumerable<T> Shrinker(T value) => [];
    }

    private sealed record SiteSwapCase(string Notation)
    {
        public override string ToString() => Notation;

        public static Arbitrary<SiteSwapCase> Arbitrary { get; } =
            new DelegateArbitrary<SiteSwapCase>(
                FsCheck.Fluent.Gen.Select(
                    FsCheck.Fluent.Gen.Elements(GeneratedSiteswaps),
                    notation => new SiteSwapCase(notation)
                )
            );
    }
}
