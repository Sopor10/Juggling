using Microsoft.Playwright;
using PlaywrightTesting.Infrastructure;
using Xunit;
using Program = Siteswaps.E2ETests.Server.Program;

namespace Siteswaps.E2ETests;

/// <summary>
/// Class fixture that shares one <see cref="BlazorWebassemblyFixture{TEntryPoint}"/> across
/// parallel test classes. Startup uses <c>Lazy&lt;Task&lt;T&gt;&gt;</c>; teardown is ref-counted.
/// </summary>
public sealed class SharedBlazorFixture : IAsyncLifetime
{
    private static readonly Lazy<Task<BlazorWebassemblyFixture<Program>>> Host = CreateHost();

    public BlazorWebassemblyFixture<Program> Fixture { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        Fixture = await Host.Value;
    }

    // Keep the host alive for this test process: class fixtures are disposed
    // between test classes, but each ephemeral runner executes one assembly.
    public Task DisposeAsync() => Task.CompletedTask;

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
