using SciFiLarpNetwork.Backend.Domain.HackingPlugs;

namespace SciFiLarpNetwork.Backend.Application.HackingPlugs;

/// <param name="RemainingUses"><see langword="null"/> for a permanent plug; 0 when the plug is exhausted.</param>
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
    long Version);
