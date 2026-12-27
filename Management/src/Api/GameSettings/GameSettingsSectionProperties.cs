using System.Text.Json;

namespace SciFiLarpNetwork.Management.Api.GameSettings;

/// <param name="Limits">The limits of each number by its name, in the sections that list them.</param>
internal sealed record GameSettingsSectionProperties(
    string Title,
    string Description,
    long Version,
    JsonElement Values,
    JsonElement Defaults,
    IReadOnlyDictionary<string, NumberLimits>? Limits = null);
