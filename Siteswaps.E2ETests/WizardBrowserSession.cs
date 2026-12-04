using Microsoft.Playwright;

namespace Siteswaps.E2ETests;

/// <summary>
/// Isolated Playwright browser context + page for a single E2E test.
/// </summary>
public sealed class WizardBrowserSession : IAsyncDisposable
{
    private WizardBrowserSession(IBrowserContext context, IPage page)
    {
        Context = context;
        Page = page;
    }

    public IBrowserContext Context { get; }

    public IPage Page { get; }

    public static async Task<WizardBrowserSession> CreateAsync(SharedBlazorFixture fixture)
    {
        await fixture.Context.ClearCookiesAsync();
        var page = await fixture.Context.NewPageAsync();
        return new WizardBrowserSession(fixture.Context, page);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var page in Context.Pages.ToArray())
        {
            if (!page.IsClosed)
            {
                await page.CloseAsync();
            }
        }
    }
}
