using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using FluentAssertions;
using Microsoft.JSInterop;
using Siteswaps.Generator.Components;
using Siteswaps.Jif.Components.Storage;

namespace Siteswaps.Test.Jif;

public sealed class BrowserLocalStorageTests
{
    [TestCase("invalid json")]
    [TestCase("{\"MaxHeight\":\"invalid\"}")]
    public async Task CorruptSettingsFallBackToDefaultsForFeeding(string json)
    {
        var storage = new BrowserLocalStorage(new StorageRuntime(json));
        var options = new JsonSerializerOptions
        {
            TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
        };

        var settings = await storage.GetItemAsync("settings", options.GetTypeInfo<SettingsDto>());

        settings.Should().BeNull();
        (settings ?? new SettingsDto()).Should().BeEquivalentTo(new SettingsDto());
    }

    [TestCase(null, null)]
    [TestCase("invalid json", null)]
    [TestCase("123", null)]
    [TestCase("\"saved\"", "saved")]
    public async Task ReadsValidEntriesAndIgnoresInvalidEntries(string? json, string? expected)
    {
        var storage = new BrowserLocalStorage(new StorageRuntime(json));
        var options = new JsonSerializerOptions
        {
            TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
        };
        var typeInfo = options.GetTypeInfo<string>();

        var result = await storage.GetItemAsync("settings", typeInfo);

        Assert.That(result, Is.EqualTo(expected));
    }

    private sealed class StorageRuntime(string? json) : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            ValueTask.FromResult((TValue)(object?)json!);

        public ValueTask<TValue> InvokeAsync<TValue>(
            string identifier,
            CancellationToken cancellationToken,
            object?[]? args
        ) => InvokeAsync<TValue>(identifier, args);
    }
}
