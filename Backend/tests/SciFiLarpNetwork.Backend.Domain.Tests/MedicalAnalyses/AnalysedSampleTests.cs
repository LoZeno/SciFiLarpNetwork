using SciFiLarpNetwork.Backend.Domain.MedicalAnalyses;

namespace SciFiLarpNetwork.Backend.Tests.Domain.MedicalAnalyses;

public sealed class AnalysedSampleTests
{
    [Theory]
    [InlineData(" xk42 ", "XK42", null)]
    [InlineData("ABCDEF0123456789", "ABCDEF0123456789", null)]
    [InlineData(" ABCDEF0123456789abcdef0123456789 ", null, "abcdef0123456789abcdef0123456789")]
    [InlineData("ABCDEF01234567890", null, null)]
    [InlineData("ABCDEF0123456789abcdef012345678Z", null, null)]
    [InlineData("AB12-CD34-EF56", null, null)]
    [InlineData("", null, null)]
    public void ScannedCodeIsToldApartByItsLength(string scanned, string? sampleCode, string? qrIdentifier) =>
        Assert.Equal(new AnalysedSample(sampleCode, qrIdentifier), AnalysedSample.FromScan(scanned));
}
