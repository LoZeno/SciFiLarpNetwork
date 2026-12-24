using SciFiLarpNetwork.Backend.Domain.GameSettings;

namespace SciFiLarpNetwork.Backend.Tests.Domain.GameSettings;

public sealed class WaitTimesTests
{
    [Fact]
    public void DefaultsAreThoseOfTheSpecification() =>
        Assert.Equal(new WaitTimes(30, 45, 45, 45), WaitTimes.Default);

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(600, true)]
    [InlineData(601, false)]
    public void MedicalAnalysisWaitIsWithinTheLimits(int seconds, bool isValid) =>
        Assert.Equal(isValid, (WaitTimes.Default with { MedicalAnalysisSeconds = seconds }).IsValid());

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(600, true)]
    [InlineData(601, false)]
    public void MedicalChemistryLabWaitIsWithinTheLimits(int seconds, bool isValid) =>
        Assert.Equal(isValid, (WaitTimes.Default with { MedicalChemistryLabSeconds = seconds }).IsValid());

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(600, true)]
    [InlineData(601, false)]
    public void BiochemistryLabWaitIsWithinTheLimits(int seconds, bool isValid) =>
        Assert.Equal(isValid, (WaitTimes.Default with { BiochemistryLabSeconds = seconds }).IsValid());

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(600, true)]
    [InlineData(601, false)]
    public void TechnicalWorkbenchWaitIsWithinTheLimits(int seconds, bool isValid) =>
        Assert.Equal(isValid, (WaitTimes.Default with { TechnicalWorkbenchSeconds = seconds }).IsValid());
}
