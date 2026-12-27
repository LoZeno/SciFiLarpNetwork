using SciFiLarpNetwork.Backend.Domain.HackingPlugs;

namespace SciFiLarpNetwork.Backend.Tests.Domain.HackingPlugs;

public sealed class PlugRulesTests
{
    public static TheoryData<PlugPower, bool> Levels => new()
    {
        { PlugPower.Guarantee(1), true },
        { PlugPower.Guarantee(int.MaxValue), true },
        { PlugPower.Guarantee(0), false },
        { new PlugPower(PlugKind.Guarantee, null, null, null), false },
        { PlugPower.Boost(1, 1) with { Level = 1 }, false },
        { PlugPower.Boost(1, 1), true }
    };

    public static TheoryData<PlugPower, bool> Boosts => new()
    {
        { PlugPower.Boost(0.01m, 1), true },
        { PlugPower.Boost(1.50m, 1), true },
        { PlugPower.Boost(0, 1), false },
        { PlugPower.Boost(-1, 1), false },
        { PlugPower.Boost(0.001m, 1), false },
        { new PlugPower(PlugKind.Boost, null, null, 1), false },
        { PlugPower.Guarantee(1) with { BoostLevels = 1 }, false },
        { PlugPower.Guarantee(1), true }
    };

    public static TheoryData<PlugPower, bool> Ceilings => new()
    {
        { PlugPower.Boost(1, 1), true },
        { PlugPower.Boost(1, 0), false },
        { new PlugPower(PlugKind.Boost, null, 1, null), false },
        { PlugPower.Guarantee(1) with { CeilingDifficulty = 1 }, false },
        { PlugPower.Guarantee(1), true }
    };

    [Theory]
    [MemberData(nameof(Levels))]
    public void OnlyAGuaranteeHasALevelFromOne(PlugPower power, bool isValid) =>
        Assert.Equal(isValid, PlugRules.IsValidLevel(power));

    [Theory]
    [MemberData(nameof(Boosts))]
    public void OnlyABoostAddsLevelsWithTwoDecimals(PlugPower power, bool isValid) =>
        Assert.Equal(isValid, PlugRules.IsValidBoost(power));

    [Theory]
    [MemberData(nameof(Ceilings))]
    public void OnlyABoostHasACeilingFromOne(PlugPower power, bool isValid) =>
        Assert.Equal(isValid, PlugRules.IsValidCeiling(power));

    [Theory]
    [InlineData(PlugUsageMode.SingleUse, 1, true)]
    [InlineData(PlugUsageMode.SingleUse, 0, false)]
    [InlineData(PlugUsageMode.SingleUse, 2, false)]
    [InlineData(PlugUsageMode.SingleUse, null, false)]
    [InlineData(PlugUsageMode.Limited, 2, true)]
    [InlineData(PlugUsageMode.Limited, 1, false)]
    [InlineData(PlugUsageMode.Limited, null, false)]
    [InlineData(PlugUsageMode.Permanent, null, true)]
    [InlineData(PlugUsageMode.Permanent, 1, false)]
    public void NewPlugStartsWithItsFullUses(PlugUsageMode mode, int? uses, bool isValid) =>
        Assert.Equal(isValid, PlugRules.AreValidUses(mode, uses, previousMode: null));

    [Theory]
    [InlineData(PlugUsageMode.SingleUse, 0, true)]
    [InlineData(PlugUsageMode.SingleUse, 2, false)]
    [InlineData(PlugUsageMode.Limited, 0, true)]
    [InlineData(PlugUsageMode.Limited, 1, true)]
    [InlineData(PlugUsageMode.Limited, -1, false)]
    public void PlugThatKeepsItsModeCanHaveFewerUses(PlugUsageMode mode, int uses, bool isValid) =>
        Assert.Equal(isValid, PlugRules.AreValidUses(mode, uses, previousMode: mode));

    [Theory]
    [InlineData(PlugUsageMode.SingleUse, 0)]
    [InlineData(PlugUsageMode.Limited, 1)]
    public void PlugThatChangesModeStartsWithItsFullUses(PlugUsageMode mode, int uses) =>
        Assert.False(PlugRules.AreValidUses(mode, uses, previousMode: PlugUsageMode.Permanent));
}
