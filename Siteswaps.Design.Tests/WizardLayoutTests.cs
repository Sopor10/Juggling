using FluentAssertions;
using Microsoft.Playwright;
using NUnit.Framework;
using Siteswaps.Design.Tests.Infrastructure;
using Siteswaps.E2ETests;

namespace Siteswaps.Design.Tests;

[TestFixture]
[Category("Ui")]
public sealed class WizardLayoutTests
{
    [Test]
    public async Task DualRangeFillRepresentsTheInclusiveSelectedClubRange()
    {
        await using var session = await WizardBrowserSession.CreateAsync(
            SharedE2EHostFixture.Host.Fixture
        );
        await session.Page.SetViewportSizeAsync(390, 844);
        var wizard = await session.Page.OpenWizardAsync(
            E2EBaseUrl.FromFixture(SharedE2EHostFixture.Host.Fixture)
        );
        await wizard.WaitUntilLoadedAsync();
        await wizard.ClickNextAsync();
        await wizard.ExpectStepAsync(1);

        var geometry = await session.Page.EvaluateAsync<double[]>(
            """
            () => {
              const fill = document.querySelector('.wizard-dualrange-fill');
              const wrap = document.querySelector('.wizard-dualrange-track-wrap');
              if (!fill || !wrap) return [0, 0, 0];
              const f = fill.getBoundingClientRect();
              const w = wrap.getBoundingClientRect();
              return [f.left - w.left, f.width, w.width];
            }
            """
        );

        geometry[2].Should().BeGreaterThan(0);
        geometry[0]
            .Should()
            .BeGreaterThan(
                geometry[2] * 0.04,
                because: "min=5 on a 2–30 inclusive track must not sit at the far left"
            );
        geometry[1]
            .Should()
            .BeGreaterThan(
                geometry[2] * 0.08,
                because: "inclusive 5–7 must cover three slots, not an exclusive [5, 7) sliver"
            );
    }

    [Test]
    public async Task LastThrowChipStaysAboveStickyNavigationAfterScroll()
    {
        await using var session = await WizardBrowserSession.CreateAsync(
            SharedE2EHostFixture.Host.Fixture
        );
        await session.Page.SetViewportSizeAsync(390, 844);
        var wizard = await session.Page.OpenWizardAsync(
            E2EBaseUrl.FromFixture(SharedE2EHostFixture.Host.Fixture)
        );
        await wizard.WaitUntilLoadedAsync();
        await wizard.ClickNextAsync();
        await wizard.ExpectStepAsync(1);

        await wizard.ThrowChips.Last.ScrollIntoViewIfNeededAsync();
        var covered = await session.Page.EvaluateAsync<bool>(
            """
            () => {
              const chip = document.querySelector(".wizard-throws [aria-label='Erlaubte Würfe'] .wizard-chip:last-child");
              const nav = document.querySelector('.wizard-nav');
              if (!chip || !nav) return false;
              const chipRect = chip.getBoundingClientRect();
              const navRect = nav.getBoundingClientRect();
              return chipRect.bottom > navRect.top + 1 && chipRect.top < navRect.bottom - 1;
            }
            """
        );

        covered.Should().BeFalse("last throw chip must remain clear of sticky wizard nav");
    }

    [Test]
    public async Task ResultsActionsDoNotOverlapTheLastCard()
    {
        await using var session = await WizardBrowserSession.CreateAsync(
            SharedE2EHostFixture.Host.Fixture
        );
        await session.Page.SetViewportSizeAsync(390, 844);
        var wizard = await session.Page.OpenWizardAsync(
            E2EBaseUrl.FromFixture(SharedE2EHostFixture.Host.Fixture)
        );
        await wizard.WaitUntilLoadedAsync();
        await wizard.AdvanceToGenerateAsync();
        await wizard.WaitForResultsAsync();

        await Assertions.Expect(wizard.SiteswapCards).Not.ToHaveCountAsync(0);
        await wizard.SiteswapCards.Last.ScrollIntoViewIfNeededAsync();
        await wizard.ResultsActions.ScrollIntoViewIfNeededAsync();
        var overlaps = await session.Page.EvaluateAsync<bool>(
            """
            () => {
              const card = document.querySelector('.wizard-results-grid .pz-siteswap-card:last-child');
              const actions = document.querySelector('.wizard-results-actions');
              if (!card || !actions) return false;
              const cardRect = card.getBoundingClientRect();
              const actionsRect = actions.getBoundingClientRect();
              return cardRect.bottom > actionsRect.top + 1 && cardRect.top < actionsRect.bottom - 1;
            }
            """
        );

        overlaps.Should().BeFalse("results actions must sit below the last card, not overlap it");
    }
}
