using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Hacking;

namespace SciFiLarpNetwork.Backend.Tests.Domain.Hacking;

/// <summary>
/// The default settings keep the chances documented in <c>docs/references/hacking-system-comparison.md</c>, for a player
/// who types at the keystroke cap.
/// </summary>
public sealed class DefaultSuccessChanceTests
{
    [Theory]
    [InlineData(1, new[] { 50, 32, 19, 10 })]
    [InlineData(2, new[] { 67, 50, 34, 21 })]
    [InlineData(3, new[] { 80, 66, 50, 35 })]
    [InlineData(4, new[] { 88, 78, 65, 50 })]
    public void ChancesAreTheDocumentedOnes(int level, int[] percentByDifficulty) =>
        Assert.All(percentByDifficulty, (percent, index) =>
            Assert.Equal(percent, Percent(HackingSettings.Default, level, difficulty: index + 1), tolerance: 1.0));

    [Theory]
    [InlineData(1, 1, 1, 16)]
    [InlineData(1, 1, 4, 1)]
    [InlineData(1, 4, 1, 33)]
    [InlineData(1, 4, 4, 7)]
    [InlineData(2, 1, 1, 5)]
    [InlineData(2, 4, 1, 10)]
    public void PenaltiesLowerTheChanceAsDocumented(int penalties, int level, int difficulty, int percent) =>
        Assert.Equal(percent,
            Percent(HackingSettings.Default with { PenaltyCharacterCount = penalties }, level, difficulty), tolerance: 1.0);

    private static double Percent(HackingSettings settings, int level, int difficulty) =>
        100 * SuccessChance.Of(
            HackingRules.RequiredHits(settings, difficulty),
            settings.PenaltyCharacterCount,
            settings.MaxKeystrokesPerSecond * HackingRules.DurationSeconds(settings, level));
}
