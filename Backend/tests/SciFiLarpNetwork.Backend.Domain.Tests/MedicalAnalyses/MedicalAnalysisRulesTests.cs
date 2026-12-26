using SciFiLarpNetwork.Backend.Domain.MedicalAnalyses;

namespace SciFiLarpNetwork.Backend.Tests.Domain.MedicalAnalyses;

public sealed class MedicalAnalysisRulesTests
{
    [Fact]
    public void EachCharacterHasItsOwnStream() =>
        Assert.NotEqual(MedicalAnalysisRules.StreamId(Guid.NewGuid()), MedicalAnalysisRules.StreamId(Guid.NewGuid()));
}
