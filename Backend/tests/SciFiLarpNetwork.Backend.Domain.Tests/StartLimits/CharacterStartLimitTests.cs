using SciFiLarpNetwork.Backend.Domain.StartLimits;

namespace SciFiLarpNetwork.Backend.Tests.Domain.StartLimits;

public sealed class CharacterStartLimitTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void NineRecentStartsAllowAnother() =>
        Assert.Null(CharacterStartLimit.WaitBeforeStart([.. Enumerable.Repeat(Now, 9)], Now));

    [Fact]
    public void TenRecentStartsWaitUntilTheOldestIsAMinuteOld() =>
        Assert.Equal(TimeSpan.FromSeconds(20),
            CharacterStartLimit.WaitBeforeStart([Now.AddSeconds(-40), .. Enumerable.Repeat(Now, 9)], Now));

    [Fact]
    public void StartAMinuteAgoNoLongerCounts() =>
        Assert.Null(CharacterStartLimit.WaitBeforeStart([Now.AddMinutes(-1), .. Enumerable.Repeat(Now, 9)], Now));

    [Fact]
    public void OnlyTheStartsThatMatterAreKept() =>
        Assert.Equal([.. Enumerable.Repeat(Now, 9), Now.AddSeconds(1)],
            CharacterStartLimit.Append([Now.AddSeconds(-1), .. Enumerable.Repeat(Now, 9)], Now.AddSeconds(1)));
}
