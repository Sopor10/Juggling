extern alias JifDetails;

using JifDetails::Siteswap.Details.CausalDiagram;

namespace Siteswaps.Generator.Components.SiteswapLab;

internal sealed class LabHandDisplay(
    IReadOnlyList<int> timeZones,
    IReadOnlyList<int> order,
    IReadOnlySet<int> disabled
)
{
    private readonly PassingHandSchedule _schedule = new(timeZones, order, disabled);

    public static int[] NormalOrder(IReadOnlyList<int> timeZones) =>
        PassingHandSchedule.NormalOrder(timeZones);

    public int LandingSlot(int person, int height, int? route = null) =>
        _schedule.LandingSlot(person, height, route);

    public int HandPeriod => _schedule.HandPeriod;

    public int HandAt(int person, int beat) => _schedule.HandAt(person, beat);

    public static bool IsPass(int fromHand, int toHand) =>
        PassingHandSchedule.IsPass(fromHand, toHand);

    public static string Label(int hand) =>
        $"{(char)('A' + hand / 2)}{(hand % 2 == 0 ? "R" : "L")}";
}
