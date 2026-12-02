using FluentAssertions;
using Microsoft.Playwright;

namespace Siteswaps.E2ETests.Ux;

/// <summary>Shared geometry and contrast checks for wizard UX contracts.</summary>
internal static class WizardUxGeometry
{
    public const float MinTouchPx = 40f;

    public const double MinBodyTextContrast = 4.5;

    public static async Task EnsureMobileViewportAsync(IPage page)
    {
        await page.SetViewportSizeAsync(390, 844);
    }

    public static async Task SwipeHorizontallyAsync(ILocator locator, int deltaX)
    {
        await locator.EvaluateAsync(
            @"((el, dx) => {
                const rect = el.getBoundingClientRect();
                const y = rect.top + Math.min(40, Math.max(8, rect.height / 2));
                const startX = dx < 0
                    ? rect.left + Math.min(rect.width - 8, Math.max(80, rect.width * 0.8))
                    : rect.left + Math.min(rect.width - 80, Math.max(8, rect.width * 0.2));
                const endX = startX + dx;
                const fire = (type, x, touchesAlive) => {
                    const touch = new Touch({
                        identifier: 1,
                        target: el,
                        clientX: x,
                        clientY: y,
                        pageX: x,
                        pageY: y,
                        radiusX: 2.5,
                        radiusY: 2.5,
                        rotationAngle: 0,
                        force: 1
                    });
                    el.dispatchEvent(new TouchEvent(type, {
                        bubbles: true,
                        cancelable: true,
                        touches: touchesAlive ? [touch] : [],
                        targetTouches: touchesAlive ? [touch] : [],
                        changedTouches: [touch]
                    }));
                };
                fire('touchstart', startX, true);
                fire('touchmove', startX + dx * 0.4, true);
                fire('touchmove', endX, true);
                fire('touchend', endX, false);
            })",
            deltaX
        );
    }

    public static async Task AssertMinTouchTargetAsync(ILocator locator, string controlName)
    {
        var box = await locator.BoundingBoxAsync();
        box.Should().NotBeNull($"{controlName} must be laid out");
        box!
            .Width.Should()
            .BeGreaterThanOrEqualTo(
                MinTouchPx,
                because: $"{controlName} width must be >= {MinTouchPx}px"
            );
        box.Height.Should()
            .BeGreaterThanOrEqualTo(
                MinTouchPx,
                because: $"{controlName} height must be >= {MinTouchPx}px"
            );
    }

    public static async Task AssertWebkitThumbMinSizeAsync(IPage page, string inputSelector)
    {
        var size = await page.EvaluateAsync<float[]>(
            @"((selector) => {
                const input = document.querySelector(selector);
                if (!input) {
                    return [0, 0];
                }
                const style = getComputedStyle(input, '::-webkit-slider-thumb');
                return [parseFloat(style.width) || 0, parseFloat(style.height) || 0];
            })",
            inputSelector
        );

        size[0]
            .Should()
            .BeGreaterThanOrEqualTo(
                MinTouchPx,
                because: "dual-range thumb width must be touch-sized"
            );
        size[1]
            .Should()
            .BeGreaterThanOrEqualTo(
                MinTouchPx,
                because: "dual-range thumb height must be touch-sized"
            );
    }

    public static async Task<string> ActiveElementSummaryAsync(IPage page)
    {
        return await page.EvaluateAsync<string>(
            @"() => {
                const el = document.activeElement;
                if (!el) {
                    return '';
                }
                const insideSheet = !!el.closest('.wizard-bottom-sheet');
                return `${el.tagName}:${insideSheet}`;
            }"
        );
    }
}
