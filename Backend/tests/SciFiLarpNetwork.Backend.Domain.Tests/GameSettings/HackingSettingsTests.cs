using System.Text.Json;
using SciFiLarpNetwork.Backend.Domain.GameSettings;

namespace SciFiLarpNetwork.Backend.Tests.Domain.GameSettings;

public sealed class HackingSettingsTests
{
    private static readonly (Func<int, HackingSettings> With, int Minimum, int Maximum)[] Numbers =
    [
        (value => HackingSettings.Default with { PenaltyCharacterCount = value }, 0, 31),
        (value => HackingSettings.Default with { MaxKeystrokesPerSecond = value }, 1, 20),
        (value => HackingSettings.Default with { RequiredHitsBase = value }, 0, 50),
        (value => HackingSettings.Default with { RequiredHitsPerDifficulty = value }, 0, 20),
        (value => HackingSettings.Default with { DurationBaseSeconds = value }, 0, 600),
        (value => HackingSettings.Default with { DurationSecondsPerLevel = value }, 0, 120),
        (value => HackingSettings.Default with { CooldownSecondsPerDifficulty = value }, 0, 900),
        (value => HackingSettings.Default with { EncryptionSecondsPerLevel = value }, 0, 300),
        (value => HackingSettings.Default with { EncryptionGroupPercent = value }, 1, 99),
        (value => HackingSettings.Default with { LongestEncryptionMinutes = value }, 1, 240),
        (value => HackingSettings.Default with { EncryptionMinimumItems = value }, 1, 200),
        (value => HackingSettings.Default with { AlertIntervalMinutes = value }, 1, 60),
        (value => HackingSettings.Default with { AlertChancePerLevel = value }, 0, 100),
        (value => HackingSettings.Default with { MinimumPlantingLevel = value }, 1, 20),
        (value => HackingSettings.Default with { PlantingBonus = value }, 0, 10),
        (value => HackingSettings.Default with { PlantedStoryHours = value }, 1, 72),
        (value => HackingSettings.Default with { RemoteDifficultyBonus = value }, 0, 10)
    ];

    public static TheoryData<HackingSettings> AtTheLimits =>
        [.. Numbers.SelectMany(number => new[] { number.With(number.Minimum), number.With(number.Maximum) })];

    public static TheoryData<HackingSettings> OutsideTheLimits =>
        [.. Numbers.SelectMany(number => new[] { number.With(number.Minimum - 1), number.With(number.Maximum + 1) })];

    [Fact]
    public void DefaultsAreThoseOfTheSpecification() =>
        Assert.Equal(new HackingSettings(0, 3, 4, 1, 44, 12, 120, 30, 50, true, 15, 10, 3, 10, 3, 2, 4, 2, false),
            HackingSettings.Default);

    [Fact]
    public void SettingsSavedBeforeANumberWasAddedTakeItsDefault()
    {
        const string saved = """
            {
              "PenaltyCharacterCount": 0, "MaxKeystrokesPerSecond": 3, "RequiredHitsBase": 4, "RequiredHitsPerDifficulty": 1,
              "DurationBaseSeconds": 44, "DurationSecondsPerLevel": 12, "CooldownSecondsPerDifficulty": 120,
              "EncryptionSecondsPerLevel": 30, "ShowLevelsToHackers": false
            }
            """;

        Assert.Equal(HackingSettings.Default, JsonSerializer.Deserialize<HackingSettings>(saved));
    }

    [Theory]
    [MemberData(nameof(AtTheLimits))]
    public void NumberAtItsLimitIsAllowed(HackingSettings settings) => Assert.True(settings.IsWithinLimits());

    [Theory]
    [MemberData(nameof(OutsideTheLimits))]
    public void NumberOutsideItsLimitsIsNotAllowed(HackingSettings settings) => Assert.False(settings.IsWithinLimits());

    [Theory]
    [InlineData(0, 0, false)]
    [InlineData(1, 0, true)]
    [InlineData(0, 1, true)]
    public void DifficultyOneNeedsAHit(int hitsBase, int hitsPerDifficulty, bool asks) =>
        Assert.Equal(asks, (HackingSettings.Default with
        {
            RequiredHitsBase = hitsBase,
            RequiredHitsPerDifficulty = hitsPerDifficulty
        }).AskForAHit());

    [Theory]
    [InlineData(9, 0, false)]
    [InlineData(4, 5, false)]
    [InlineData(10, 0, true)]
    [InlineData(5, 5, true)]
    [InlineData(0, 10, true)]
    public void LevelOneNeedsTenSeconds(int baseSeconds, int secondsPerLevel, bool isEnough) =>
        Assert.Equal(isEnough, (HackingSettings.Default with
        {
            DurationBaseSeconds = baseSeconds,
            DurationSecondsPerLevel = secondsPerLevel
        }).GiveLevelOneEnoughTime());
}
