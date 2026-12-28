using System.Text.Json.Serialization;
using Siteswap.Details.Jif;
using Siteswaps.Components.CausalDiagram;

namespace Siteswaps.Components.Details;

[JsonSerializable(typeof(JifPattern))]
[JsonSerializable(typeof(SetupDraft))]
internal sealed partial class ComponentsJsonContext : JsonSerializerContext { }
