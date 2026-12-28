using System.Text.Json.Serialization;
using Siteswap.Details.Jif;

namespace Siteswaps.Jif.Components;

[JsonSerializable(typeof(JifPattern))]
public sealed partial class JifJsonContext : JsonSerializerContext { }
