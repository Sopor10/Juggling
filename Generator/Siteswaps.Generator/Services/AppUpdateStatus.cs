using System.Text.Json.Serialization;

namespace Siteswaps.Generator.Services;

[JsonConverter(typeof(JsonStringEnumConverter<AppUpdateStatus>))]
public enum AppUpdateStatus
{
    Unsupported,
    UpToDate,
    UpdateAvailable,
    CheckFailed,
}
