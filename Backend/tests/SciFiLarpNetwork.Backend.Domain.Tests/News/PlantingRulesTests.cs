using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.News;

namespace SciFiLarpNetwork.Backend.Tests.Domain.News;

public sealed class PlantingRulesTests
{
    [Theory]
    [InlineData(null, false)]
    [InlineData(2, false)]
    [InlineData(3, true)]
    [InlineData(4, true)]
    public void PlantingNeedsTheMinimumLevel(int? hackingLevel, bool expected) =>
        Assert.Equal(expected, PlantingRules.MayPlant(hackingLevel, HackingSettings.Default));

    [Theory]
    [InlineData(0, 2, 2)]
    [InlineData(3, 2, 5)]
    [InlineData(3, 0, 3)]
    [InlineData(0, 0, 1)]
    public void DifficultyIsTheNetworksLevelAndTheBonusButAtLeastOne(int networkLevel, int bonus, int expected) =>
        Assert.Equal(expected,
            PlantingRules.Difficulty(networkLevel, HackingSettings.Default with { PlantingBonus = bonus }));

    [Fact]
    public void StoryStartsOnTheMinuteItIsPlantedIn() =>
        Assert.Equal(new DateTimeOffset(2026, 12, 31, 22, 7, 0, TimeSpan.Zero),
            PlantingRules.StartOf(new DateTimeOffset(2026, 12, 31, 22, 7, 59, 999, TimeSpan.Zero)));

    [Fact]
    public void StoryEndsWhenItsLifeIsOver()
    {
        var startsAt = new DateTimeOffset(2026, 12, 31, 22, 0, 0, TimeSpan.Zero);

        Assert.Equal(new DateTimeOffset(2027, 1, 1, 2, 0, 0, TimeSpan.Zero),
            PlantingRules.EndOf(startsAt, HackingSettings.Default));
    }
}
