using SciFiLarpNetwork.Backend.Domain.GameSettings;

namespace SciFiLarpNetwork.Backend.Domain.Hacking;

/// <summary>Shows administrators what hacking settings give before they save them (SPEC-26).</summary>
public static class HackingPreview
{
    public const int HighestLevel = 8;

    public static IReadOnlyList<HackingPreviewRow> Of(HackingSettings settings) =>
        [.. Enumerable.Range(1, HighestLevel).Select(level => new HackingPreviewRow(
            level,
            HackingRules.RequiredHits(settings, level),
            HackingRules.CooldownSeconds(settings, level),
            HackingRules.DurationSeconds(settings, level),
            HackingRules.EncryptionKeys(settings, level),
            HackingRules.ShortestEncryptionSeconds(settings, level)))];
}
