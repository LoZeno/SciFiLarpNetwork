using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Hacking;

namespace SciFiLarpNetwork.Backend.Tests.Domain.Hacking;

public sealed class HackingRulesTests
{
    public static TheoryData<decimal, int> DefaultDurations => new()
    {
        { 1m, 56 }, { 1.5m, 62 }, { 2m, 68 }, { 3m, 80 }, { 4m, 92 }, { 8m, 140 }
    };

    public static TheoryData<decimal, int> HalfSeconds => new() { { 1.04m, 10 }, { 1.05m, 11 }, { 1.15m, 12 }, { 1.25m, 13 } };

    [Theory]
    [InlineData(1, 5)]
    [InlineData(2, 6)]
    [InlineData(3, 7)]
    [InlineData(4, 8)]
    [InlineData(8, 12)]
    [InlineData(10, 14)]
    [InlineData(int.MaxValue, 2147483651)]
    public void RequiredHitsFollowTheDifficulty(int difficulty, long hits) =>
        Assert.Equal(hits, HackingRules.RequiredHits(HackingSettings.Default, difficulty));

    [Fact]
    public void RequiredHitsAreNeverBelowOne() =>
        Assert.Equal(1, HackingRules.RequiredHits(
            HackingSettings.Default with { RequiredHitsBase = 0, RequiredHitsPerDifficulty = 0 }, 4));

    [Theory]
    [MemberData(nameof(DefaultDurations))]
    public void DurationFollowsTheEffectiveLevel(decimal effectiveLevel, int seconds) =>
        Assert.Equal(seconds, HackingRules.DurationSeconds(HackingSettings.Default, effectiveLevel));

    [Theory]
    [MemberData(nameof(HalfSeconds))]
    public void HalfASecondIsRoundedUp(decimal effectiveLevel, int seconds) =>
        Assert.Equal(seconds, HackingRules.DurationSeconds(
            HackingSettings.Default with { DurationBaseSeconds = 0, DurationSecondsPerLevel = 10 }, effectiveLevel));

    [Theory]
    [InlineData(296, 3596)]
    [InlineData(297, 3600)]
    [InlineData(int.MaxValue, 3600)]
    public void DurationStopsAtAnHour(int effectiveLevel, int seconds) =>
        Assert.Equal(seconds, HackingRules.DurationSeconds(HackingSettings.Default, effectiveLevel));

    [Fact]
    public void HighestPossibleLevelStillHasADuration() =>
        Assert.Equal(HackingRules.MaximumDurationSeconds,
            HackingRules.DurationSeconds(HackingSettings.Default, decimal.MaxValue));

    [Fact]
    public void DurationThatIgnoresTheLevelStaysTheSameAtAnyLevel() =>
        Assert.Equal(44, HackingRules.DurationSeconds(
            HackingSettings.Default with { DurationSecondsPerLevel = 0 }, decimal.MaxValue));

    [Theory]
    [InlineData(1, 120)]
    [InlineData(2, 240)]
    [InlineData(4, 480)]
    [InlineData(10, 1200)]
    [InlineData(int.MaxValue, 257698037640)]
    public void CooldownFollowsTheDifficulty(int difficulty, long seconds) =>
        Assert.Equal(seconds, HackingRules.CooldownSeconds(HackingSettings.Default, difficulty));

    [Fact]
    public void ZeroTurnsTheCooldownOff() =>
        Assert.Equal(0, HackingRules.CooldownSeconds(
            HackingSettings.Default with { CooldownSecondsPerDifficulty = 0 }, 4));

    [Theory]
    [InlineData(1, 90)]
    [InlineData(2, 180)]
    [InlineData(3, 270)]
    [InlineData(4, 360)]
    [InlineData(int.MaxValue, 193273528230)]
    public void EncryptionKeysFollowTheLevel(int level, long keys) =>
        Assert.Equal(keys, HackingRules.EncryptionKeys(HackingSettings.Default, level));

    [Fact]
    public void EncryptionAsksForAtLeastOneKey() =>
        Assert.Equal(1, HackingRules.EncryptionKeys(HackingSettings.Default with { EncryptionSecondsPerLevel = 0 }, 4));

    [Theory]
    [InlineData(1, 30)]
    [InlineData(4, 120)]
    public void ShortestEncryptionFollowsTheLevel(int level, long seconds) =>
        Assert.Equal(seconds, HackingRules.ShortestEncryptionSeconds(HackingSettings.Default, level));

    [Fact]
    public void PlugAddsItsLevelsToTheHackingLevel() => Assert.Equal(2.5m, HackingRules.EffectiveLevel(2, 0.5m));

    [Fact]
    public void PlugGivesNoLevelToACharacterThatCannotHack() => Assert.Null(HackingRules.EffectiveLevel(null, 4m));

    [Fact]
    public void AlphabetHas32DifferentCharacters() => Assert.Equal(32, HackingRules.Alphabet.Distinct().Count());
}
