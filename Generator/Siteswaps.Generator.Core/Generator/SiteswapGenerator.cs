using System.Runtime.CompilerServices;
using Siteswaps.Generator.Core.Generator.Filter;
using Siteswaps.Generator.Core.Generator.Filter.Combinatorics;

namespace Siteswaps.Generator.Core.Generator;

public class SiteswapGenerator
{
    /// <summary>Bounds the fast path by its maximum materialized output size.</summary>
    private const long MaxLandingPermutationOutputEntries = 10_000_000;

    public SiteswapGenerator(SiteswapGeneratorInput input)
        : this(new NoFilter(), input) { }

    public SiteswapGenerator(ISiteswapFilter filter, SiteswapGeneratorInput input)
    {
        Filter = filter;
        FilterAlwaysAccepts = filter is NoFilter;
        Input = input;
        PartialSiteswap = UsesLandingPermutationGenerator
            ? null!
            : PartialSiteswap.Standard(Input.Period, Input.MaxHeight);
    }

    private ISiteswapFilter Filter { get; }
    private bool FilterAlwaysAccepts { get; }
    private SiteswapGeneratorInput Input { get; }
    private PartialSiteswap PartialSiteswap { get; }

    internal bool UsesLandingPermutationGenerator =>
        FilterAlwaysAccepts
        && (long)Input.Period * Math.Max(Input.StopCriteria.MaxNumberOfResults, 0)
            <= MaxLandingPermutationOutputEntries;

    public IEnumerable<Siteswap> Generate(CancellationToken token = default)
    {
        using var cancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(token);
        cancellationTokenSource.CancelAfter(Input.StopCriteria.TimeOut);

        var results = new List<Siteswap>();
        if (UsesLandingPermutationGenerator)
        {
            new LandingPermutationGenerator(Input).Generate(
                cancellationTokenSource.Token,
                results,
                Input.StopCriteria.MaxNumberOfResults
            );
        }
        else
        {
            BackTrack(0, cancellationTokenSource.Token, results);
        }
        return results;
    }

    public async IAsyncEnumerable<Siteswap> GenerateAsync(
        [EnumeratorCancellation] CancellationToken token
    )
    {
        using var cancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(token);
        cancellationTokenSource.CancelAfter(Input.StopCriteria.TimeOut);
        var progress = new GenerationProgress();
        await foreach (var siteswap in BackTrackAsync(0, progress, cancellationTokenSource.Token))
        {
            yield return siteswap;
        }
    }

    private sealed class GenerationProgress
    {
        public int ResultCount { get; set; }
        public int VisitedNodes { get; set; }
    }

    private async IAsyncEnumerable<Siteswap> BackTrackAsync(
        int uniqueMaxIndex,
        GenerationProgress progress,
        [EnumeratorCancellation] CancellationToken token
    )
    {
        if (HasReachedStopCriteria(progress, token))
            yield break;

        var bounds = GetCurrentBounds(uniqueMaxIndex);
        if (bounds.Min > bounds.Max)
            yield break;

        for (var i = bounds.Max; i >= bounds.Min; i--)
        {
            if (!await PrepareNextNodeAsync(progress, token))
                yield break;

            await foreach (
                var siteswap in GenerateAtCurrentValueAsync(
                    i,
                    bounds.UniqueMax,
                    uniqueMaxIndex,
                    progress,
                    token
                )
            )
                yield return siteswap;
        }
    }

    private async IAsyncEnumerable<Siteswap> GenerateAtCurrentValueAsync(
        int value,
        int uniqueMax,
        int uniqueMaxIndex,
        GenerationProgress progress,
        [EnumeratorCancellation] CancellationToken token
    )
    {
        if (!PartialSiteswap.FillCurrentPosition(value))
            yield break;
        if (!CanFulfillCurrentPattern())
        {
            PartialSiteswap.ResetCurrentPosition();
            yield break;
        }
        if (PartialSiteswap.IsFilled())
        {
            var result = TryCreateResult(uniqueMax, progress);
            if (result is not null)
                yield return result;
            yield break;
        }

        PartialSiteswap.MoveForward();
        try
        {
            var nextUniqueMaxIndex = value == uniqueMax ? uniqueMaxIndex + 1 : 0;
            await foreach (var siteswap in BackTrackAsync(nextUniqueMaxIndex, progress, token))
                yield return siteswap;
        }
        finally
        {
            PartialSiteswap.MoveBack();
        }
    }

    private bool HasReachedStopCriteria(GenerationProgress progress, CancellationToken token) =>
        token.IsCancellationRequested
        || progress.ResultCount >= Input.StopCriteria.MaxNumberOfResults;

    private static async Task YieldForBrowserResponsivenessAsync(GenerationProgress progress)
    {
        progress.VisitedNodes++;
        if ((progress.VisitedNodes & 255) == 0)
            await Task.Yield();
    }

    private async Task<bool> PrepareNextNodeAsync(
        GenerationProgress progress,
        CancellationToken token
    )
    {
        await YieldForBrowserResponsivenessAsync(progress);
        return !HasReachedStopCriteria(progress, token);
    }

    private (int UniqueMax, int Min, int Max) GetCurrentBounds(int uniqueMaxIndex)
    {
        var uniqueMax =
            PartialSiteswap.Items[uniqueMaxIndex] != -1
                ? PartialSiteswap.Items[uniqueMaxIndex]
                : PartialSiteswap.Items[uniqueMaxIndex - 1];
        var min = Input.MinHeight;
        var max = uniqueMax;
        PartialSiteswap.ResetCurrentPosition();

        var remainingAfterCurrent = Input.Period - PartialSiteswap.LastFilledPosition - 1;
        if (remainingAfterCurrent > 0)
            TightenBounds(ref min, ref max);

        return (uniqueMax, min, max);
    }

    private void TightenBounds(ref int min, ref int max)
    {
        var targetSum = Input.NumberOfObjects * Input.Period;
        var partialSum = PartialSiteswap.PartialSum;
        var remainingPosition = PartialSiteswap.LastFilledPosition + 1;
        min = Math.Max(min, targetSum - partialSum - GetMaxSumToGenerate(remainingPosition));

        var minimumRemainingSum = GetMinSumToGenerate(remainingPosition);
        if (minimumRemainingSum < int.MaxValue)
            max = Math.Min(max, targetSum - partialSum - minimumRemainingSum);
    }

    private Siteswap? TryCreateResult(int uniqueMax, GenerationProgress progress)
    {
        var targetSum = Input.NumberOfObjects * Input.Period;
        if (PartialSiteswap.PartialSum != targetSum || PartialSiteswap.Items[^1] == uniqueMax)
        {
            PartialSiteswap.ResetCurrentPosition();
            return null;
        }

        progress.ResultCount++;
        var result = Siteswap.CreateFromGenerated(PartialSiteswap.AsSpan());
        PartialSiteswap.ResetCurrentPosition();
        return result;
    }

    private bool CanFulfillCurrentPattern()
    {
        if (FilterAlwaysAccepts)
            return true;

        return Filter.IsRotationAware
            ? Filter.CanFulfillAnyRotation(PartialSiteswap)
            : Filter.CanFulfill(PartialSiteswap);
    }

    private void BackTrack(int uniqueMaxIndex, CancellationToken token, List<Siteswap> results)
    {
        if (token.IsCancellationRequested || results.Count >= Input.StopCriteria.MaxNumberOfResults)
            return;

        var min = Input.MinHeight;
        var uniqueMax =
            PartialSiteswap.Items[uniqueMaxIndex] != -1
                ? PartialSiteswap.Items[uniqueMaxIndex]
                : PartialSiteswap.Items[uniqueMaxIndex - 1];
        var max = uniqueMax;

        PartialSiteswap.ResetCurrentPosition();

        var targetSum = Input.NumberOfObjects * Input.Period;
        var partialSumBeforeCurrent = PartialSiteswap.PartialSum;
        var remainingAfterCurrent = Input.Period - PartialSiteswap.LastFilledPosition - 1;

        if (remainingAfterCurrent > 0)
        {
            var maxSumRest = GetMaxSumToGenerate(PartialSiteswap.LastFilledPosition + 1);
            var minSumRest = GetMinSumToGenerate(PartialSiteswap.LastFilledPosition + 1);

            var tightMin = targetSum - partialSumBeforeCurrent - maxSumRest;
            if (tightMin > min)
                min = tightMin;

            if (minSumRest < int.MaxValue)
            {
                var tightMax = targetSum - partialSumBeforeCurrent - minSumRest;
                if (tightMax < max)
                    max = tightMax;
            }
        }

        if (min > max)
            return;

        for (var i = max; i >= min; i--)
        {
            if (results.Count >= Input.StopCriteria.MaxNumberOfResults)
                return;

            if (PartialSiteswap.FillCurrentPosition(i) is false)
                continue;

            bool canFulfill;
            if (FilterAlwaysAccepts)
            {
                canFulfill = true;
            }
            else if (Filter.IsRotationAware)
            {
                canFulfill = Filter.CanFulfillAnyRotation(PartialSiteswap);
            }
            else
            {
                canFulfill = Filter.CanFulfill(PartialSiteswap);
            }
            if (canFulfill is false)
            {
                PartialSiteswap.ResetCurrentPosition();
                continue;
            }

            if (PartialSiteswap.IsFilled())
            {
                if (PartialSiteswap.PartialSum != targetSum)
                {
                    PartialSiteswap.ResetCurrentPosition();
                    continue;
                }

                if (PartialSiteswap.Items[^1] != uniqueMax)
                {
                    results.Add(Siteswap.CreateFromGenerated(PartialSiteswap.AsSpan()));
                }
                PartialSiteswap.ResetCurrentPosition();
                continue;
            }

            PartialSiteswap.MoveForward();
            BackTrack(i == uniqueMax ? uniqueMaxIndex + 1 : 0, token, results);
            PartialSiteswap.MoveBack();
        }
    }

    private int GetMaxSumToGenerate(int fromIndex)
    {
        int maxSum = 0;
        int interfaceIndex = Input.Period + Input.MaxHeight - 2;
        for (int i = Input.Period - 1; i >= fromIndex; i--)
        {
            interfaceIndex = PartialSiteswap.FindFreeLandingAtOrBefore(interfaceIndex, i);
            if (interfaceIndex < i)
                return 0;

            maxSum += interfaceIndex - i;
            interfaceIndex--;
        }
        return maxSum;
    }

    private int GetMinSumToGenerate(int fromIndex)
    {
        int minSum = 0;
        int interfaceIndex = fromIndex + Input.MinHeight;
        for (int i = fromIndex; i < Input.Period; i++)
        {
            interfaceIndex = PartialSiteswap.FindFreeLandingAtOrAfter(
                interfaceIndex,
                i + Input.MaxHeight
            );
            if (interfaceIndex == int.MaxValue)
                return int.MaxValue;

            minSum += interfaceIndex - i;
            interfaceIndex++;
        }
        return minSum;
    }
}
