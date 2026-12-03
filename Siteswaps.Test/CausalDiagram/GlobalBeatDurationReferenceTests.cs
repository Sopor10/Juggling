using System.Numerics;
using FluentAssertions;
using Siteswaps.Components.CausalDiagram;

namespace Siteswaps.Test.CausalDiagram;

public sealed class GlobalBeatDurationReferenceTests
{
    [Test]
    public void Generated_integral_feeding_schedules_match_the_BigInteger_reference()
    {
        for (var seed = 0; seed < 128; seed++)
        {
            var firstCount = 1 + seed % 16;
            var secondCount = 1 + (seed * 7) % 16;
            var state = CausalDiagramEditorState.CreateFeedingPattern(
                firstCount,
                secondCount,
                $"reference-{seed}"
            );

            ShouldMatchReference(state, $"generated seed {seed}: {firstCount}/{secondCount}");
        }
    }

    [Test]
    public void Fractional_negative_and_decimal_boundary_schedules_match_the_BigInteger_reference()
    {
        var states = new[]
        {
            CreateState(
                2.4m,
                ["A", "B"],
                ("A", 0.3m),
                ("A", 1.5m),
                ("B", 0.3m),
                ("B", 1.1m),
                ("B", 1.9m)
            ),
            CreateState(
                6m,
                ["A", "B"],
                ("A", -0.5m),
                ("A", 2.5m),
                ("B", -2m),
                ("B", 0m),
                ("B", 2m)
            ),
            CreateState(
                0.125m,
                ["A"],
                ("A", -0.03125m),
                ("A", 0.03125m),
                ("A", 0.09375m)
            ),
            CreateState(
                1.2345678901234567890123456789m,
                ["A", "B"],
                ("A", -0.0000000000000000000000000001m),
                ("A", 0.6172839450617283945061728394m),
                ("B", 0.1234567890123456789012345678m)
            ),
            CreateState(decimal.MaxValue, []),
            CreateState(decimal.MinValue, []),
            CreateState(4_294_967_297m, []),
            CreateState(0m, []),
            CreateState(0m, ["A"], ("A", 0m)),
            CreateState(-6m, []),
        };

        for (var index = 0; index < states.Length; index++)
            ShouldMatchReference(states[index], $"boundary case {index}");
    }

    private static CausalDiagramEditorState CreateState(
        decimal cycleLength,
        string[] jugglerIds,
        params (string JugglerId, decimal StartTime)[] throws
    ) =>
        new()
        {
            CycleLength = cycleLength,
            Jugglers = jugglerIds.Select(id => new EditorJuggler(id, id)).ToList(),
            Throws = throws
                .Select(
                    (item, index) =>
                        new EditorThrow(
                            $"T{index}",
                            item.JugglerId,
                            index % 2 == 0 ? "R" : "L",
                            item.StartTime
                        )
                )
                .ToList(),
        };

    private static void ShouldMatchReference(CausalDiagramEditorState state, string context)
    {
        var expected = Capture(() => ReferenceGlobalBeatDuration(state));
        var actual = Capture(state.GetGlobalBeatDuration);

        actual.ExceptionType.Should().Be(expected.ExceptionType, context);
        if (expected.ExceptionType is null)
            actual.Value.Should().Be(expected.Value, context);
    }

    private static Outcome Capture(Func<decimal> calculate)
    {
        try
        {
            return new Outcome(calculate(), null);
        }
        catch (Exception exception)
        {
            return new Outcome(null, exception.GetType());
        }
    }

    private static decimal ReferenceGlobalBeatDuration(CausalDiagramEditorState state)
    {
        var durations = new List<ReferenceFraction>
        {
            ReferenceFraction.Approximate(state.CycleLength),
        };
        foreach (var juggler in state.Jugglers)
        {
            var nodes = state
                .Throws.Where(node => node.JugglerId == juggler.Id)
                .OrderBy(node => node.StartTime)
                .ToArray();
            var beatDuration = state.CycleLength / Math.Max(1, nodes.Length);
            durations.Add(ReferenceFraction.Approximate(beatDuration));
            if (nodes.Length == 0)
                continue;

            var phase = nodes[0].StartTime % beatDuration;
            durations.Add(ReferenceFraction.Approximate(phase));
            for (var index = 0; index < nodes.Length; index++)
            {
                var expected = (phase + index * beatDuration) % state.CycleLength;
                var deviation = (nodes[index].StartTime - expected) % beatDuration;
                if (deviation < 0)
                    deviation += beatDuration;
                if (
                    deviation <= 0.000000000000000000000001m
                    || beatDuration - deviation <= 0.000000000000000000000001m
                )
                    deviation = 0;
                durations.Add(ReferenceFraction.Approximate(deviation));
            }
        }

        return durations.Aggregate(ReferenceFraction.GreatestCommonDivisor).ToDecimal();
    }

    private readonly record struct Outcome(decimal? Value, Type? ExceptionType);

    private readonly record struct ReferenceFraction(BigInteger Numerator, BigInteger Denominator)
    {
        public static ReferenceFraction Approximate(decimal value)
        {
            value = Math.Abs(value);
            for (var denominator = 1; denominator <= 1_000; denominator++)
            {
                var numerator = decimal.Round(
                    value * denominator,
                    0,
                    MidpointRounding.AwayFromZero
                );
                if (Math.Abs(value - numerator / denominator) <= 0.000000000000000000000001m)
                    return Create(new BigInteger(numerator), denominator);
            }

            var bits = decimal.GetBits(value);
            var integer =
                new BigInteger((uint)bits[0])
                | new BigInteger((uint)bits[1]) << 32
                | new BigInteger((uint)bits[2]) << 64;
            var scale = (bits[3] >> 16) & 0x7F;
            return Create(integer, BigInteger.Pow(10, scale));
        }

        public static ReferenceFraction GreatestCommonDivisor(
            ReferenceFraction left,
            ReferenceFraction right
        )
        {
            var commonDenominator = LeastCommonMultiple(left.Denominator, right.Denominator);
            var leftNumerator = left.Numerator * (commonDenominator / left.Denominator);
            var rightNumerator = right.Numerator * (commonDenominator / right.Denominator);
            return Create(
                BigInteger.GreatestCommonDivisor(leftNumerator, rightNumerator),
                commonDenominator
            );
        }

        public decimal ToDecimal() => (decimal)Numerator / (decimal)Denominator;

        private static ReferenceFraction Create(BigInteger numerator, BigInteger denominator)
        {
            if (denominator.IsZero)
                throw new DivideByZeroException();
            if (denominator.Sign < 0)
            {
                numerator = -numerator;
                denominator = -denominator;
            }
            var divisor = BigInteger.GreatestCommonDivisor(BigInteger.Abs(numerator), denominator);
            return new ReferenceFraction(numerator / divisor, denominator / divisor);
        }

        private static BigInteger LeastCommonMultiple(BigInteger left, BigInteger right) =>
            left / BigInteger.GreatestCommonDivisor(left, right) * right;
    }
}
