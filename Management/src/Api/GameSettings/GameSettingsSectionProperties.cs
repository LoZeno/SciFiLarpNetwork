using System.Text.Json;

namespace SciFiLarpNetwork.Management.Api.GameSettings;

internal sealed record GameSettingsSectionProperties(
    string Title,
    string Description,
    long Version,
    JsonElement Values,
    JsonElement Defaults);
