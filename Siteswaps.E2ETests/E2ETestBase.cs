using NUnit.Framework;

namespace Siteswaps.E2ETests;

public abstract class E2ETestBase
{
    protected SharedBlazorFixture Host { get; private set; } = null!;

    [OneTimeSetUp]
    public async Task InitializeSharedHost()
    {
        Host = new SharedBlazorFixture();
        await Host.InitializeAsync();
    }
}

[SetUpFixture]
public sealed class E2EAssemblyLifetime
{
    [OneTimeTearDown]
    public Task DisposeSharedHost() => SharedBlazorFixture.DisposeAsync();
}
