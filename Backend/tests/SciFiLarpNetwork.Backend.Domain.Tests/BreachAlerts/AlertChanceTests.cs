using SciFiLarpNetwork.Backend.Domain.BreachAlerts;

namespace SciFiLarpNetwork.Backend.Tests.Domain.BreachAlerts;

public sealed class AlertChanceTests
{
    [Theory]
    [InlineData(10, 1, 10)]
    [InlineData(10, 4, 40)]
    [InlineData(30, 4, 100)]
    [InlineData(0, 9, 0)]
    [InlineData(100, int.MaxValue, 100)]
    public void ChanceGrowsWithTheLevelUpToAHundredPercent(int chancePerLevel, int level, int percent) =>
        Assert.Equal(percent, AlertChance.Percent(chancePerLevel, level));

    [Theory]
    [InlineData(0, 179, 0)]
    [InlineData(0, 180, 1)]
    [InlineData(179, 181, 1)]
    [InlineData(180, 359, 0)]
    [InlineData(170, 540, 3)]
    public void EachFullIntervalOfTheTotalCountsOnce(int beforeSeconds, int afterSeconds, int intervals) =>
        Assert.Equal(intervals, AlertChance.IntervalsPassed(
            TimeSpan.FromSeconds(beforeSeconds), TimeSpan.FromSeconds(afterSeconds), intervalMinutes: 3));
}
