using Avalonia.Media;

namespace SciFiLarpNetwork.Management.Themes;

/// <summary>A network theme's colours and default background (SPEC-46), shared with the web client.</summary>
/// <param name="Name">The theme's stable API name, such as <c>blue</c>.</param>
/// <param name="Base">Button fills and network names; text on it is white.</param>
/// <param name="Light">Lights and highlights.</param>
/// <param name="Background">The <c>avares://</c> path of the theme's bundled SVG background.</param>
public sealed record NetworkThemeLook(string Name, Color Base, Color Light, string Background);
