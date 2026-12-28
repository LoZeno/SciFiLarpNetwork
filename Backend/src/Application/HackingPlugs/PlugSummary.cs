using SciFiLarpNetwork.Backend.Domain.HackingPlugs;

namespace SciFiLarpNetwork.Backend.Application.HackingPlugs;

/// <param name="RemainingUses"><see langword="null"/> for a permanent plug; 0 when the plug is exhausted.</param>
/// <param name="HasCode">Whether the plug can be used; a new plug gets its code when its card is printed.</param>
public sealed record PlugSummary(
    Guid PlugId,
    string Name,
    PlugKind Kind,
    int? Level,
    decimal? BoostLevels,
    int? CeilingDifficulty,
    PlugUsageMode UsageMode,
    int? RemainingUses,
    bool IsArchived,
    bool HasCode,
    long Version);
