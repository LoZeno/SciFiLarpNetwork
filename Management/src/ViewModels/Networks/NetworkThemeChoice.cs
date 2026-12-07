using SciFiLarpNetwork.Management.Themes;

namespace SciFiLarpNetwork.Management.ViewModels.Networks;

/// <param name="Name">The theme's stable name, sent to the API.</param>
/// <param name="Title">The theme's localized title, from the API.</param>
public sealed record NetworkThemeChoice(string Name, string Title)
{
    /// <summary>The theme's colours and background; Blue's when the API names a theme this client does not know.</summary>
    public NetworkThemeLook Look { get; } = NetworkThemeLooks.For(Name);
}
