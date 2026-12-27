namespace SciFiLarpNetwork.Management.Api.HackingPlugs;

/// <param name="RemainingUses"><see langword="null"/> for a permanent plug.</param>
public sealed record HackingPlugProperties(
    Guid PlugId,
    string Name,
    string Kind,
    int? Level,
    decimal? BoostLevels,
    int? CeilingDifficulty,
    string UsageMode,
    int? RemainingUses,
    bool IsArchived,
    long Version)
{
    public const string Guarantee = "guarantee";
    public const string Boost = "boost";
    public const string SingleUse = "singleUse";
    public const string Limited = "limited";
    public const string Permanent = "permanent";
}
