using FluentAssertions;
using Siteswaps.Components.Details;

namespace Siteswaps.Test.Components;

public class DetailPassDestinationTests
{
    [Test]
    public void FiveBeatPatternForThreeJugglers_UsesContinuousBeatForDestinations()
    {
        var model = DetailViewModel.TryCreate("84445", 3)!;

        model
            .Jugglers[0]
            .Throws.Select(throwItem => throwItem.Destination)
            .Should()
            .Equal("C", "B", "B", "C", "B");
        model
            .Jugglers[1]
            .Throws.Select(throwItem => throwItem.Destination)
            .Should()
            .Equal("C", "A", "C", "A", "C");
        model
            .Jugglers[2]
            .Throws.Select(throwItem => throwItem.Destination)
            .Should()
            .Equal("A", "B", "A", "A", "B");
        model
            .Jugglers[0]
            .Throws.Select(throwItem => throwItem.Hand)
            .Should()
            .Equal("R", "L", "R", "L", "R");
    }
}
