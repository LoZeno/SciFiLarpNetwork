using SciFiLarpNetwork.Backend.Infrastructure.Secrets;

namespace SciFiLarpNetwork.Backend.Infrastructure.AccessCards;

/// <summary>Access code text: 12 characters in three groups of four.</summary>
internal static class AccessCodeText
{
    public static GroupedCodeText Text { get; } = new(12);
}
