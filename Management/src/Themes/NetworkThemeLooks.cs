using System.Text.Json;
using Avalonia.Media;

namespace SciFiLarpNetwork.Management.Themes;

/// <summary>The theme colours and backgrounds from the shared <c>Themes/themes.json</c>, embedded at build time.</summary>
internal static class NetworkThemeLooks
{
    private const string DefaultThemeName = "blue";
    private const string ResourceName = "SciFiLarpNetwork.Management.Themes.themes.json";

    private static readonly Lazy<IReadOnlyDictionary<string, NetworkThemeLook>> Looks = new(Load);

    /// <summary>Returns the named theme, or Blue when the name is unknown.</summary>
    public static NetworkThemeLook For(string name) =>
        Looks.Value.TryGetValue(name, out var look) ? look : Looks.Value[DefaultThemeName];

    private static Dictionary<string, NetworkThemeLook> Load()
    {
        using var stream = typeof(NetworkThemeLooks).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"The embedded resource {ResourceName} is missing.");
        using var document = JsonDocument.Parse(stream);
        return document.RootElement.GetProperty("themes").EnumerateArray()
            .Select(ToLook)
            .ToDictionary(look => look.Name, StringComparer.Ordinal);
    }

    private static NetworkThemeLook ToLook(JsonElement theme)
    {
        var name = theme.GetProperty("name").GetString()!;
        return new NetworkThemeLook(
            name,
            Color.Parse(theme.GetProperty("base").GetString()!),
            Color.Parse(theme.GetProperty("light").GetString()!),
            $"avares://SciFiLarpNetwork.Management/Themes/backgrounds/{name}.svg");
    }
}
