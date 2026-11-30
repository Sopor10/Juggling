using Siteswaps.Generator.Core.Generator;
using Siteswaps.Generator.Core.Generator.Filter;

namespace Siteswaps.Generator.Api.Test;

[TestFixture]
public sealed class RustGeneratorParityTests
{
    [TestCase(3, 13, 0, 8)]
    [TestCase(3, 10, 0, 5)]
    [TestCase(3, 5, 0, 3)]
    [TestCase(5, 10, 2, 7)]
    [TestCase(5, 10, 2, 6)]
    [TestCase(5, 5, 0, 3)]
    [TestCase(7, 13, 2, 8)]
    [TestCase(4, 7, 5, 6)]
    public void Rust_generator_matches_dotnet_golden_master(
        int period,
        int maxHeight,
        int minHeight,
        int balls
    )
    {
        var input = new SiteswapGeneratorInput(period, balls, minHeight, maxHeight)
        {
            StopCriteria = new StopCriteria(TimeSpan.FromSeconds(60), 100_000),
        };

        var expected = new SiteswapGenerator(new NoFilter(), input).Generate().ToArray();
        var actual = RustGeneratorAdapter.Generate(input);

        Assert.That(
            actual.Select(x => x.ToString()),
            Is.EqualTo(expected.Select(x => x.ToString()))
        );
    }
}
