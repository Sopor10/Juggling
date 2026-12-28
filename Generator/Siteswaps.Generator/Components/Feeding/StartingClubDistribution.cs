using Siteswaps.Generator.Components.SiteswapLab;
using Siteswaps.Generator.Core.Passing;

namespace Siteswaps.Generator.Components.Feeding;

/// <summary>UI-facing adapter for the domain starting-club calculation.</summary>
public static class StartingClubDistribution
{
    public static ClubHands ForJuggler(
        IReadOnlyList<int> heights,
        int juggler,
        int numberOfJugglers = 1
    )
    {
        var result = StartingClubCalculator.ForJuggler(heights, juggler, numberOfJugglers);
        return new ClubHands(result.Left, result.Right);
    }

    public static ClubHands ForPerson(PassingEditorState state, int person)
    {
        ArgumentNullException.ThrowIfNull(state);
        var pattern = new PassingPatternSnapshot(
            state.Period,
            state.ActiveTimeZoneCount,
            state
                .People.Select(editorPerson => new PassingPersonPattern(
                    editorPerson.TimeZone,
                    editorPerson.Cells.Select(cell => cell.Height).ToArray(),
                    editorPerson.Cells.Select(cell => cell.TargetPerson).ToArray()
                ))
                .ToArray()
        );
        var result = StartingClubCalculator.ForPerson(pattern, person);
        return new ClubHands(result.Left, result.Right);
    }
}
