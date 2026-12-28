using System.Text.Json.Serialization;
using Siteswap.Details.Jif;

namespace Siteswaps.Components.Details;

[JsonSerializable(typeof(JifPattern))]
[JsonSerializable(typeof(PersistedSettings))]
public sealed partial class ComponentsStorageJsonContext : JsonSerializerContext { }
