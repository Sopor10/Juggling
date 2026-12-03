using Siteswaps.E2ETests;

namespace Siteswaps.Design.Tests;

[SetUpFixture]
public sealed class SharedE2EHostFixture
{
    public static SharedBlazorFixture Host { get; private set; } = null!;

    [OneTimeSetUp]
    public async Task InitializeAsync()
    {
        Host = new SharedBlazorFixture();
        await Host.InitializeAsync();
    }

    [OneTimeTearDown]
    public Task DisposeAsync() => SharedBlazorFixture.DisposeAsync();
}
