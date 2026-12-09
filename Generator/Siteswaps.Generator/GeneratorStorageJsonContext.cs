using System.Text.Json.Serialization;
using Siteswaps.Generator.Components;
using Siteswaps.Generator.Components.WizardPage;

namespace Siteswaps.Generator;

[JsonSerializable(typeof(SettingsDto))]
[JsonSerializable(typeof(WizardGenerationCacheEntry))]
[JsonSerializable(typeof(bool))]
internal sealed partial class GeneratorStorageJsonContext : JsonSerializerContext { }
