using PlaywrightTesting.Infrastructure;
using Program = Siteswaps.E2ETests.Server.Program;

namespace Siteswaps.E2ETests;

/// <summary>Shares a single host for the lifetime of the E2E test assembly.</summary>
public sealed class SharedBlazorFixture
{
    private static readonly Lazy<Task<BlazorWebassemblyFixture<Program>>> Host = new(
        CreateHost,
        LazyThreadSafetyMode.ExecutionAndPublication
    );

    public BlazorWebassemblyFixture<Program> Fixture { get; private set; } = null!;

    public async Task InitializeAsync() => Fixture = await Host.Value.ConfigureAwait(false);

    public static async Task DisposeAsync()
    {
        if (Host.IsValueCreated && Host.Value.IsCompletedSuccessfully)
        {
            var fixture = await Host.Value.ConfigureAwait(false);
            await fixture.DisposeAsync().ConfigureAwait(false);
        }
    }

    private static async Task<BlazorWebassemblyFixture<Program>> CreateHost()
    {
        var fixture = new BlazorWebassemblyFixture<Program>();
        await fixture.InitializeAsync();
        await E2ECulture.InstallAsync(fixture.Context);
        return fixture;
    }
}
