using Microsoft.Playwright;
using PlaywrightTesting.Infrastructure;
using Program = Siteswaps.E2ETests.Server.Program;

namespace Siteswaps.E2ETests;

/// <summary>
/// Isolated Playwright browser context + page for a single E2E test.
/// </summary>
public sealed class WizardBrowserSession : IAsyncDisposable
{
    private static readonly SemaphoreSlim ContextGate = new(1, 1);
    private static IBrowser? SharedBrowser;
    private static IBrowserContext? SharedContext;

    private WizardBrowserSession(IBrowserContext context, IPage page)
    {
        Context = context;
        Page = page;
    }

    public IBrowserContext Context { get; }

    public IPage Page { get; }

    public static async Task<WizardBrowserSession> CreateAsync(
        BlazorWebassemblyFixture<Program> fixture
    )
    {
        var browser = fixture.Context?.Browser
            ?? throw new InvalidOperationException("Playwright browser is not available.");

        await ContextGate.WaitAsync();
        try
        {
            if (!ReferenceEquals(SharedBrowser, browser) || SharedContext is null)
            {
                SharedContext = await browser.NewContextAsync(E2ECulture.NewContextOptions());
                await BlazorTestServerProxy.InstallAsync(SharedContext, fixture);
                await E2ECulture.InstallAsync(SharedContext, resetStorage: true);
                SharedBrowser = browser;
            }

            await SharedContext.ClearCookiesAsync();
            var page = await SharedContext.NewPageAsync();
            return new WizardBrowserSession(SharedContext, page);
        }
        finally
        {
            ContextGate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var page in Context.Pages)
        {
            if (!page.IsClosed)
            {
                await page.CloseAsync();
            }
        }
    }
}
