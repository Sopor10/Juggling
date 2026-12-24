using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.JSInterop;

namespace Siteswaps.Jif.Components.Storage;

public sealed class BrowserLocalStorage(IJSRuntime jsRuntime) : IBrowserLocalStorage
{
    public async ValueTask<T?> GetItemAsync<T>(
        string key,
        JsonTypeInfo<T> typeInfo,
        CancellationToken cancellationToken = default
    )
    {
        var json = await jsRuntime.InvokeAsync<string?>(
            "localStorage.getItem",
            cancellationToken,
            key
        );
        if (json is null)
            return default;

        try
        {
            return JsonSerializer.Deserialize(json, typeInfo);
        }
        catch (JsonException)
        {
            // A stale or damaged entry must not prevent the application from rendering.
            return default;
        }
    }

    public async ValueTask SetItemAsync<T>(
        string key,
        T value,
        JsonTypeInfo<T> typeInfo,
        CancellationToken cancellationToken = default
    )
    {
        var json = JsonSerializer.Serialize(value, typeInfo);
        await jsRuntime.InvokeVoidAsync("localStorage.setItem", cancellationToken, key, json);
    }

    public async ValueTask RemoveItemAsync(
        string key,
        CancellationToken cancellationToken = default
    ) => await jsRuntime.InvokeVoidAsync("localStorage.removeItem", cancellationToken, key);
}
