using SciFiLarpNetwork.Backend.Domain.News;

namespace SciFiLarpNetwork.Backend.Tests.Domain.News;

public sealed class NewsFeedRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Kira = new("6f1d1f0e-54a5-4a37-9d8f-0c8b7d1f2a11");
    private static readonly Guid Vex = new("b2c9a1de-2f8c-4f0a-8a55-93f1d0c4e722");

    [Theory]
    [InlineData(1, 1)]
    [InlineData(1000, 1)]
    [InlineData(1001, 2)]
    [InlineData(3_599_001, 3600)]
    [InlineData(3_600_001, 3600)]
    public void WaitIsRoundedUpToWholeSecondsAndIsAtMostAnHour(int milliseconds, int expected) =>
        Assert.Equal(expected, NewsFeedRules.SecondsUntil(Now.AddMilliseconds(milliseconds), Now));

    [Fact]
    public void WaitForAChangeYearsAheadIsAnHour() =>
        Assert.Equal(3600, NewsFeedRules.SecondsUntil(Now.AddYears(500), Now));

    [Fact]
    public void ReadMarkOfTheSameCharacterAndStoryIsAlwaysTheSame() =>
        Assert.Equal(NewsFeedRules.ReadMarkId(Kira, Vex), NewsFeedRules.ReadMarkId(Kira, Vex));

    [Fact]
    public void ReadMarkTellsTheCharacterFromTheStory() =>
        Assert.NotEqual(NewsFeedRules.ReadMarkId(Kira, Vex), NewsFeedRules.ReadMarkId(Vex, Kira));
}
