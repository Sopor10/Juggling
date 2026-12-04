using Microsoft.Playwright;
using PlaywrightTesting.Infrastructure;
using Xunit;
using Program = Siteswaps.E2ETests.Server.Program;

namespace Siteswaps.E2ETests;

/// <summary>
/// Class fixture that shares one <see cref="BlazorWebassemblyFixture{TEntryPoint}"/> for the
/// test process. Startup uses <c>Lazy&lt;Task&lt;T&gt;&gt;</c> so all test classes reuse one host.
/// </summary>
public sealed class SharedBlazorFixture : IAsyncLifetime
{
    private static readonly Lazy<Task<BlazorWebassemblyFixture<Program>>> Host = CreateHost();

    public BlazorWebassemblyFixture<Program> Fixture { get; private set; } = null!;

    public IBrowserContext Context { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        Fixture = await Host.Value;
        var browser = Fixture.Context?.Browser
            ?? throw new InvalidOperationException("Playwright browser is not available.");
        Context = await browser.NewContextAsync(E2ECulture.NewContextOptions());
        await BlazorTestServerProxy.InstallAsync(Context, Fixture);
        await E2ECulture.InstallAsync(Context, resetStorage: true);
    }

    public async Task DisposeAsync() => await Context.DisposeAsync();

    private static Lazy<Task<BlazorWebassemblyFixture<Program>>> CreateHost() =>
        new(
            async () =>
            {
                var fixture = new BlazorWebassemblyFixture<Program>();
                await fixture.InitializeAsync();
                await E2ECulture.InstallAsync(fixture.Context);
                return fixture;
            },
            LazyThreadSafetyMode.ExecutionAndPublication
        );
}
