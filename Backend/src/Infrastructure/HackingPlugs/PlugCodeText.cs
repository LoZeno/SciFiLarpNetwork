using SciFiLarpNetwork.Backend.Infrastructure.Secrets;

namespace SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs;

/// <summary>Plug code text: 16 characters in four groups of four, about 79 bits.</summary>
internal static class PlugCodeText
{
    public static GroupedCodeText Text { get; } = new(16);
}
