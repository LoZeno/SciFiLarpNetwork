using SciFiLarpNetwork.Backend.Domain.Hacking;

namespace SciFiLarpNetwork.Backend.Domain.HackingPlugs;

/// <summary>What a plug does. Each kind has its own numbers; those of the other kind are <see langword="null"/>.</summary>
/// <param name="Level">The highest difficulty a guarantee plug wins.</param>
/// <param name="BoostLevels">What a boost plug adds to the hacking level.</param>
/// <param name="CeilingDifficulty">The highest difficulty a boost plug works on.</param>
public sealed record PlugPower(PlugKind Kind, int? Level, decimal? BoostLevels, int? CeilingDifficulty)
{
    public static PlugPower Guarantee(int level) => new(PlugKind.Guarantee, level, null, null);

    public static PlugPower Boost(decimal boostLevels, int ceilingDifficulty) =>
        new(PlugKind.Boost, null, boostLevels, ceilingDifficulty);

    public bool AppliesTo(int difficulty) => difficulty <= (Kind == PlugKind.Guarantee ? Level : CeilingDifficulty);

    /// <summary>The hacking level a challenge is played with when this plug applies.</summary>
    public decimal EffectiveLevel(int hackingLevel) =>
        HackingRules.EffectiveLevel(hackingLevel, BoostLevels ?? 0)!.Value;

    /// <summary>How hard it is to track a hacker who used this plug at <paramref name="hackingLevel"/> (SPEC-70).</summary>
    public int TrackingDifficulty(int hackingLevel) =>
        Level ?? (int)Math.Min(int.MaxValue, Math.Ceiling(EffectiveLevel(hackingLevel)));
}
