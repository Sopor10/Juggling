using Siteswaps.Generator.Core.Generator;
using Siteswaps.Generator.Core.Generator.Filter;
using Siteswaps.Generator.Core.Generator.Filter.Combinatorics;
using Siteswaps.Generator.Core.Generator.Filter.NumberFilter;

namespace Siteswaps.Generator.Api.Test;

[TestFixture]
public sealed class RustGeneratorFilterParityTests
{
    [Test]
    public void Rust_filters_match_dotnet_filter_outputs()
    {
        var cases = new (string Name, ISiteswapFilter Filter, string Json)[]
        {
            (
                "number count",
                new FilterBuilder(Input).ExactOccurence([5], 2).Build(),
                "{\"type\":\"numberCount\",\"numbers\":[5],\"amount\":2,\"mode\":\"exact\"}"
            ),
            (
                "global pattern",
                new FilterBuilder(Input)
                    .FlexiblePattern(
                        [
                            [2],
                            [-1],
                            [3],
                        ],
                        2,
                        true
                    )
                    .Build(),
                "{\"type\":\"pattern\",\"slots\":[[2],[-1],[3],[-1],[-1]],\"jugglers\":2,\"mode\":\"global\",\"rotation\":0,\"minHeight\":0,\"maxHeight\":8}"
            ),
            (
                "personalized number",
                new PersonalizedNumberFilter(
                    2,
                    0,
                    8,
                    [5],
                    1,
                    PersonalizedNumberFilter.Type.Exact,
                    0
                ),
                "{\"type\":\"personalizedNumber\",\"numbers\":[5],\"amount\":1,\"mode\":\"exact\",\"jugglers\":2,\"from\":0}"
            ),
            (
                "number of passes",
                new FilterBuilder(Input).ExactNumberOfPasses(2, 2).Build(),
                "{\"type\":\"numberOfPasses\",\"amount\":2,\"jugglers\":2,\"maxHeight\":8}"
            ),
            (
                "state pattern",
                new FilterBuilder(Input)
                    .WithState(
                        new StatePattern([
                            StateValue.Occupied,
                            StateValue.Free,
                            StateValue.DontCare,
                            StateValue.Free,
                        ])
                    )
                    .Build(),
                "{\"type\":\"state\",\"values\":[1,0,2,0],\"maxHeight\":8}"
            ),
            (
                "state and rotation-aware pattern share a phase",
                new AndFilter(
                    new ISiteswapFilter[]
                    {
                        new FilterBuilder(Input)
                            .WithState(
                                new StatePattern([
                                    StateValue.Occupied,
                                    StateValue.Free,
                                    StateValue.DontCare,
                                    StateValue.Free,
                                ])
                            )
                            .Build(),
                        new RotationAwareFlexiblePatternFilter(
                            [
                                [2],
                                [4],
                            ],
                            2,
                            Input,
                            0
                        ),
                    }
                ),
                "{\"type\":\"all\",\"filters\":[{\"type\":\"state\",\"values\":[1,0,2,0],\"maxHeight\":8},{\"type\":\"pattern\",\"slots\":[[2],[-1],[4],[-1],[-1]],\"jugglers\":2,\"mode\":\"juggler\",\"rotation\":0,\"minHeight\":0,\"maxHeight\":8}]}"
            ),
            (
                "not rotation-aware pattern",
                new NotFilter(
                    new RotationAwareFlexiblePatternFilter(
                        [
                            [2],
                            [4],
                        ],
                        2,
                        Input,
                        0
                    )
                ),
                "{\"type\":\"not\",\"filter\":{\"type\":\"pattern\",\"slots\":[[2],[-1],[4],[-1],[-1]],\"jugglers\":2,\"mode\":\"juggler\",\"rotation\":0,\"minHeight\":0,\"maxHeight\":8}}"
            ),
            (
                "interface",
                new InterfaceFilter(
                    [
                        [2],
                        [-1],
                        [-1],
                        [-1],
                        [-1],
                    ],
                    2,
                    Input,
                    true
                ),
                "{\"type\":\"interface\",\"landing\":[[2],[-1],[-1],[-1],[-1]],\"jugglers\":2,\"allowRotation\":true}"
            ),
        };

        foreach (var (name, filter, filterJson) in cases)
        {
            var expected = new SiteswapGenerator(filter, Input)
                .Generate()
                .Select(x => x.ToString())
                .ToArray();
            var requestJson =
                $"{{\"config\":{{\"period\":5,\"balls\":3,\"min\":0,\"max\":8,\"limit\":1000,\"timeoutMs\":60000}},\"filter\":{filterJson}}}";
            var actual = RustGeneratorAdapter
                .GenerateJson(requestJson)
                .Select(x => x.ToString())
                .ToArray();
            Assert.That(actual, Is.EqualTo(expected), name);
        }
    }

    private static SiteswapGeneratorInput Input =>
        new(5, 3, 0, 8) { StopCriteria = new StopCriteria(TimeSpan.FromSeconds(60), 1000) };
}
