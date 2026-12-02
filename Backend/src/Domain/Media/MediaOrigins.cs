using System.Text.Json;

namespace SciFiLarpNetwork.Backend.Domain.Media;

/// <summary>The fixed list of origins and their names in the API, which match the JSON enum names.</summary>
public static class MediaOrigins
{
    public static IReadOnlyList<MediaOrigin> All { get; } = Enum.GetValues<MediaOrigin>();

    public static string Name(MediaOrigin origin) => JsonNamingPolicy.CamelCase.ConvertName(origin.ToString());

    /// <summary>
    /// Reads an origin by its API name only, so numbers and names outside the fixed list are refused.
    /// </summary>
    public static bool TryParse(string? name, out MediaOrigin origin)
    {
        foreach (var candidate in All)
        {
            if (string.Equals(Name(candidate), name, StringComparison.Ordinal))
            {
                origin = candidate;
                return true;
            }
        }

        origin = default;
        return false;
    }
}
