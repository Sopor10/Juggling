using System.Text.Json.Serialization.Metadata;

namespace Siteswaps.Jif.Components.Storage;

public interface IBrowserLocalStorage
{
    ValueTask<T?> GetItemAsync<T>(
        string key,
        JsonTypeInfo<T> typeInfo,
        CancellationToken cancellationToken = default
    );

    ValueTask SetItemAsync<T>(
        string key,
        T value,
        JsonTypeInfo<T> typeInfo,
        CancellationToken cancellationToken = default
    );

    ValueTask RemoveItemAsync(string key, CancellationToken cancellationToken = default);
}
