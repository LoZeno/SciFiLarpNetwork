using SciFiLarpNetwork.Backend.Domain.MedicalAnalyses;

namespace SciFiLarpNetwork.Backend.Tests.Domain.MedicalAnalyses;

public sealed class MedicalAnalysisRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void NineRecentStartsAllowAnother() =>
        Assert.Null(MedicalAnalysisRules.WaitBeforeStart([.. Enumerable.Repeat(Now, 9)], Now));

    [Fact]
    public void TenRecentStartsWaitUntilTheOldestIsAMinuteOld() =>
        Assert.Equal(TimeSpan.FromSeconds(20),
            MedicalAnalysisRules.WaitBeforeStart([Now.AddSeconds(-40), .. Enumerable.Repeat(Now, 9)], Now));

    [Fact]
    public void StartAMinuteAgoNoLongerCounts() =>
        Assert.Null(MedicalAnalysisRules.WaitBeforeStart([Now.AddMinutes(-1), .. Enumerable.Repeat(Now, 9)], Now));

    [Fact]
    public void EachCharacterHasItsOwnStream() =>
        Assert.NotEqual(MedicalAnalysisRules.StreamId(Guid.NewGuid()), MedicalAnalysisRules.StreamId(Guid.NewGuid()));
}
