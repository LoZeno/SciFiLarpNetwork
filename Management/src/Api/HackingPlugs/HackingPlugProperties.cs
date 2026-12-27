namespace SciFiLarpNetwork.Management.Api.HackingPlugs;

/// <param name="RemainingUses"><see langword="null"/> for a permanent plug.</param>
/// <param name="HasCode">Whether the card of the plug was printed; a new plug has no code until then.</param>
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
    bool HasCode,
    long Version)
{
    public const string Guarantee = "guarantee";
    public const string Boost = "boost";
    public const string SingleUse = "singleUse";
    public const string Limited = "limited";
    public const string Permanent = "permanent";
}
