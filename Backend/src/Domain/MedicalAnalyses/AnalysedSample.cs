using SciFiLarpNetwork.Backend.Domain.Conditions;
using SciFiLarpNetwork.Backend.Domain.Copies;

namespace SciFiLarpNetwork.Backend.Domain.MedicalAnalyses;

/// <summary>What a character analyses: a sample code, a card's QR identifier, or neither.</summary>
/// <param name="SampleCode">The sample code in its stored form.</param>
/// <param name="QrIdentifier">A QR identifier in its stored form; it may be of a card other than a character's.</param>
public sealed record AnalysedSample(string? SampleCode, string? QrIdentifier)
{
    /// <summary>
    /// Tells a scanned code apart by its length: a QR identifier has 32 hexadecimal digits, a sample code 3–16 letters
    /// and digits (WEBFORM-07).
    /// </summary>
    public static AnalysedSample FromScan(string scannedCode) =>
        SampleCodes.IsValid(scannedCode)
            ? new AnalysedSample(SampleCodes.Normalize(scannedCode), null)
            : new AnalysedSample(null, CopyQrCodes.Normalize(scannedCode));
}
