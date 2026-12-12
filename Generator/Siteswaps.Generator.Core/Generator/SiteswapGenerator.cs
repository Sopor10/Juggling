using System.Runtime.CompilerServices;
using Siteswaps.Generator.Core.Generator.Filter;
using Siteswaps.Generator.Core.Generator.Filter.Combinatorics;

namespace Siteswaps.Generator.Core.Generator;

public class SiteswapGenerator
{
    public SiteswapGenerator(SiteswapGeneratorInput input)
        : this(new NoFilter(), input) { }

    public SiteswapGenerator(ISiteswapFilter filter, SiteswapGeneratorInput input)
    {
        Filter = filter;
        FilterAlwaysAccepts = filter is NoFilter;
        Input = input;
        PartialSiteswap = PartialSiteswap.Standard(Input.Period, Input.MaxHeight);
    }

    private ISiteswapFilter Filter { get; }
    private bool FilterAlwaysAccepts { get; }
    private SiteswapGeneratorInput Input { get; }
    private PartialSiteswap PartialSiteswap { get; }

    public IEnumerable<Siteswap> Generate(CancellationToken token = default)
    {
        using var cancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(token);
        cancellationTokenSource.CancelAfter(Input.StopCriteria.TimeOut);

        var results = new List<Siteswap>();
        BackTrack(0, cancellationTokenSource.Token, results);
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
            yield break;

        for (var i = max; i >= min; i--)
        {
            if ((++progress.VisitedNodes & 255) == 0)
                await Task.Yield();

            if (HasReachedStopCriteria(progress, token))
                yield break;

            if (PartialSiteswap.FillCurrentPosition(i) is false)
                continue;

            var canFulfill = CanFulfillCurrentPattern();

            if (canFulfill is false)
            {
                PartialSiteswap.ResetCurrentPosition();
                continue;
            }

            if (PartialSiteswap.IsFilled())
            {
                if (
                    PartialSiteswap.PartialSum == targetSum
                    && PartialSiteswap.Items[^1] != uniqueMax
                )
                {
                    progress.ResultCount++;
                    try
                    {
                        yield return Siteswap.CreateFromGenerated(PartialSiteswap.AsSpan());
                    }
                    finally
                    {
                        PartialSiteswap.ResetCurrentPosition();
                    }
                }
                else
                {
                    PartialSiteswap.ResetCurrentPosition();
                }

                continue;
            }

            PartialSiteswap.MoveForward();
            try
            {
                await foreach (
                    var siteswap in BackTrackAsync(
                        i == uniqueMax ? uniqueMaxIndex + 1 : 0,
                        progress,
                        token
                    )
                )
                {
                    yield return siteswap;
                }
            }
            finally
            {
                PartialSiteswap.MoveBack();
            }
        }
    }

    private bool HasReachedStopCriteria(GenerationProgress progress, CancellationToken token) =>
        token.IsCancellationRequested
        || progress.ResultCount >= Input.StopCriteria.MaxNumberOfResults;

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
