using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.HackingPlugs;

namespace SciFiLarpNetwork.Backend.Tests.Domain.HackingPlugs;

public sealed class PlugUseRulesTests
{
    private static readonly HackingTarget[] TargetsWithoutPlugs =
        [HackingTarget.Network, HackingTarget.NewsStory, HackingTarget.PlantedStory, HackingTarget.TrackedHacker];

    public static TheoryData<PlugPower, int, PlugUseRefusal?> Difficulties => new()
    {
        { PlugPower.Guarantee(5), 5, null },
        { PlugPower.Guarantee(5), 6, PlugUseRefusal.PlugTooWeak },
        { PlugPower.Boost(3, 5), 5, null },
        { PlugPower.Boost(3, 5), 6, PlugUseRefusal.PlugTooWeak }
    };

    [Theory]
    [MemberData(nameof(Difficulties))]
    public void PlugWorksUpToItsOwnDifficulty(PlugPower power, int difficulty, PlugUseRefusal? refusal) =>
        Assert.Equal(refusal, PlugUseRules.Refusal(power, isArchived: false, remainingUses: null, difficulty));

    [Fact]
    public void ArchivedPlugIsRefused() =>
        Assert.Equal(PlugUseRefusal.PlugArchived,
            PlugUseRules.Refusal(PlugPower.Guarantee(5), isArchived: true, remainingUses: 1, difficulty: 1));

    [Theory]
    [InlineData(0, PlugUseRefusal.PlugExhausted)]
    [InlineData(1, null)]
    public void PlugNeedsAUseLeft(int remainingUses, PlugUseRefusal? refusal) =>
        Assert.Equal(refusal, PlugUseRules.Refusal(PlugPower.Guarantee(5), isArchived: false, remainingUses, difficulty: 1));

    [Fact]
    public void NetworksStoriesAndTrackedHackersTakeNoPlug() =>
        Assert.Equal(TargetsWithoutPlugs, Enum.GetValues<HackingTarget>().Where(target => !PlugUseRules.AcceptsPlugs(target)));

    [Fact]
    public void BoostRaisesTheHackingLevelByAFraction() =>
        Assert.Equal(3.5m, PlugPower.Boost(1.5m, 5).EffectiveLevel(2));

    [Fact]
    public void GuaranteeKeepsTheHackingLevel() => Assert.Equal(2m, PlugPower.Guarantee(5).EffectiveLevel(2));

    [Fact]
    public void HugeBoostStaysANumber() =>
        Assert.True(PlugPower.Boost(decimal.MaxValue, 5).EffectiveLevel(int.MaxValue) > int.MaxValue);
}
