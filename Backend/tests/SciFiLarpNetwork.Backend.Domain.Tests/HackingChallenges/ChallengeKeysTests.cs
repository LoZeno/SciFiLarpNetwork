using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.HackingChallenges;

namespace SciFiLarpNetwork.Backend.Tests.Domain.HackingChallenges;

public sealed class ChallengeKeysTests
{
    private const char OtherKey = '!';

    private static readonly DateTimeOffset Start = new(2026, 5, 1, 20, 0, 0, TimeSpan.Zero);

    private static readonly ChallengeTerms Terms = new(
        RequiredHits: 5, MaxKeystrokesPerSecond: 3, PenaltyCharacterCount: 2, DeadlineUtc: Start.AddSeconds(60));

    private static ChallengeProgress Fresh => ChallengeProgress.Start(new ChallengeCharacters('A', "BC"), Start);

    [Theory]
    [InlineData("A", 3)]
    [InlineData("a", 3)]
    [InlineData("B", 1)]
    [InlineData("D", 2)]
    public void KeyChangesTheHits(string key, long hits) => Assert.Equal(hits, Play(Fresh with { Hits = 2 }, key, 5).Hits);

    [Fact]
    public void PenaltyNeverGoesBelowZero() => Assert.Equal(0, Play(Fresh, "C", 5).Hits);

    [Fact]
    public void KeysAfterTheLastHitAreNotTaken() => Assert.Equal(2, Play(Fresh with { Hits = 4 }, "AAAA", 5).NextKey);

    [Fact]
    public void CharactersAreDrawnAgainAfterEveryKey()
    {
        var draws = Enumerable.Range(0, 50).Select(_ => Play(Fresh, "D", 5).Characters.Target);

        Assert.True(draws.Distinct().Count() > 1);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 3)]
    [InlineData(6, 18)]
    [InlineData(10, 30)]
    [InlineData(12, 30)]
    public void KeysAreSavedUpForTenSeconds(int seconds, int taken) =>
        Assert.Equal(taken, Play(Fresh, Keys(36), seconds).NextKey - 1);

    [Fact]
    public void ThrottledKeysChangeNothing()
    {
        var progress = Play(Fresh, Keys(3), 1);

        Assert.Same(progress, Play(progress, Keys(10), 1));
    }

    [Fact]
    public void AllKeysOfASixSecondGapAreTakenInTheMiddle()
    {
        var progress = Play(Fresh, Keys(60), 10);

        Assert.Equal(18, Play(progress, Keys(18), 16).NextKey - progress.NextKey);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void PaceOfTheGroupsDoesNotChangeHowManyKeysCount(int secondsBetweenGroups)
    {
        var progress = Fresh;
        for (var second = secondsBetweenGroups; second <= 20; second += secondsBetweenGroups)
        {
            progress = Play(progress, Keys(100), second);
        }

        Assert.Equal(60, progress.NextKey - 1);
    }

    [Theory]
    [InlineData(60)]
    [InlineData(69)]
    public void NoKeysAreSavedUpAfterTheEnd(int seconds)
    {
        var progress = Play(Fresh, Keys(100), 58);

        Assert.Equal(6, Play(progress, Keys(100), seconds).NextKey - progress.NextKey);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(31)]
    public void DrawnCharactersAreAllDifferent(int penaltyCount)
    {
        var drawn = ChallengeCharacters.Draw(penaltyCount);

        Assert.Equal(penaltyCount + 1, drawn.Penalties.Append(drawn.Target).Intersect(HackingRules.Alphabet).Count());
    }

    [Fact]
    public void TextOfTheCharactersHidesThem() => Assert.Equal("ChallengeCharacters", new ChallengeCharacters('A', "BC").ToString());

    private static string Keys(int count) => new(OtherKey, count);

    private static ChallengeProgress Play(ChallengeProgress progress, string keys, int seconds) =>
        ChallengeKeys.Play(progress, Terms, keys, Start.AddSeconds(seconds));
}
