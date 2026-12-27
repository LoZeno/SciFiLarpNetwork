using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.HackingChallenges;
using SciFiLarpNetwork.Backend.Domain.Skills;

namespace SciFiLarpNetwork.Backend.Tests.Domain.HackingChallenges;

public sealed class HackingChallengeRulesTests
{
    private static readonly DateTimeOffset End = new(2026, 5, 1, 20, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(HackingTarget.Datapad, GameFlag.ImprovesHacking)]
    [InlineData(HackingTarget.TrackedHacker, GameFlag.ImprovesCybersecurity)]
    public void LevelComesFromTheKindOfChallenge(HackingTarget target, GameFlag flag) =>
        Assert.Equal(flag, HackingChallengeRules.LevelFlag(target));

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(0, 2, 2)]
    [InlineData(3, 2, 5)]
    [InlineData(int.MaxValue, 2, int.MaxValue)]
    public void DifficultyIsTheLevelWithTheBonus(int level, int bonus, int difficulty) =>
        Assert.Equal(difficulty, HackingChallengeRules.Difficulty(level, bonus));

    [Fact]
    public void CooldownIsProportionalToTheDifficulty() =>
        Assert.Equal(End.AddSeconds(360), HackingChallengeRules.CooldownUntil(HackingSettings.Default, 3, End));

    [Fact]
    public void CooldownOfZeroIsOff() => Assert.Null(
        HackingChallengeRules.CooldownUntil(HackingSettings.Default with { CooldownSecondsPerDifficulty = 0 }, 3, End));

    [Fact]
    public void CooldownOfTheHighestDifficultyIsStillADate() =>
        Assert.True(HackingChallengeRules.CooldownUntil(HackingSettings.Default, int.MaxValue, End) > End.AddYears(90));
}
