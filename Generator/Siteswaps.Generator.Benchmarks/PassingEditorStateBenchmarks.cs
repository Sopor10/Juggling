using BenchmarkDotNet.Attributes;
using Siteswaps.Generator.Components;
using Siteswaps.Generator.Components.SiteswapLab;

namespace Siteswaps.Generator.Test.Performance;

[MemoryDiagnoser]
public class PassingEditorStateBenchmarks
{
    private int[] timeZones = [];
    private int[][] heights = [];
    private int[][] targets = [];

    [Params(3, 5)]
    public int People { get; set; }

    [Params(2, 5)]
    public int Period { get; set; }

    [Params(2, 3)]
    public int ZoneCount { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        timeZones = Enumerable.Range(0, People).Select(person => person % ZoneCount).ToArray();
        heights = Enumerable.Range(0, People).Select(_ => new int[Period]).ToArray();
        targets = Enumerable.Range(0, People).Select(_ => new int[Period]).ToArray();
        for (var person = 0; person < People; person++)
        {
            for (var beat = 0; beat < Period; beat++)
            {
                var targetPerson = (person + 1) % People;
                var targetBeat = (beat + 1) % Period;
                var beatDelta = (targetBeat - beat + Period) % Period;
                var height = beatDelta * ZoneCount + timeZones[targetPerson] - timeZones[person];
                while (height < 1)
                    height += ZoneCount * Period;

                targets[person][beat] = targetPerson;
                heights[person][beat] = height;
            }
        }
    }

    [Benchmark]
    public int InitializeAndNormalizeTimeZones()
    {
        var state = CreateInitialState();
        ApplyTimeZones(state);
        return state.ActiveTimeZoneCount;
    }

    [Benchmark]
    public int InitializeAndAssignPatternCells()
    {
        var state = CreateInitialState();
        ApplyTimeZones(state);
        for (var person = 0; person < People; person++)
        {
            for (var beat = 0; beat < Period; beat++)
            {
                state.SetHeight(person, beat, heights[person][beat]);
                if (!state.SetTarget(person, beat, targets[person][beat]))
                    throw new InvalidOperationException(
                        "Benchmark pattern must have valid targets."
                    );
            }
        }

        return state.People.Sum(person => person.Cells.Sum(cell => cell.Height));
    }

    private PassingEditorState CreateInitialState()
    {
        var state = new PassingEditorState(new string('3', Period), SettingsDto.MaxMaxHeight);
        state.SetPersonCount(People);
        return state;
    }

    private void ApplyTimeZones(PassingEditorState state)
    {
        for (var person = 0; person < People; person++)
        {
            while (state.People[person].TimeZone != timeZones[person])
                state.CycleTimeZone(person);
        }
    }
}
