using System.Text.Json;
using SciFiLarpNetwork.Backend.Domain.GameSettings;

namespace SciFiLarpNetwork.Backend.Tests.Domain.GameSettings;

public sealed class WaitTimesTests
{
    [Fact]
    public void DefaultsAreThoseOfTheSpecification() =>
        Assert.Equal(new WaitTimes(30, 45, 45, 45, 5, 5), WaitTimes.Default);

    [Fact]
    public void WaitTimesSavedBeforeTheIdentificationWaitsHaveTheirDefaults() =>
        Assert.Equal(new WaitTimes(1, 2, 3, 4, 5, 5), JsonSerializer.Deserialize<WaitTimes>(
            """
            {"MedicalAnalysisSeconds":1,"MedicalChemistryLabSeconds":2,"BiochemistryLabSeconds":3,"TechnicalWorkbenchSeconds":4}
            """));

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

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(600, true)]
    [InlineData(601, false)]
    public void ItemIdentificationWaitIsWithinTheLimits(int seconds, bool isValid) =>
        Assert.Equal(isValid, (WaitTimes.Default with { ItemIdentificationSeconds = seconds }).IsValid());

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(600, true)]
    [InlineData(601, false)]
    public void SubstanceIdentificationWaitIsWithinTheLimits(int seconds, bool isValid) =>
        Assert.Equal(isValid, (WaitTimes.Default with { SubstanceIdentificationSeconds = seconds }).IsValid());
}
