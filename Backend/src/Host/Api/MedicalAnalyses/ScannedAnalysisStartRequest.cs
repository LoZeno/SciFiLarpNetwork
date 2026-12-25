using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.MedicalAnalyses;

/// <param name="RequestId">The client request id; the same one again returns the first analysis.</param>
/// <param name="ScannedCode">The text of the scanned QR code, unchecked.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ScannedAnalysisStartRequest(
    [property: JsonRequired] Guid RequestId,
    [property: JsonRequired] string ScannedCode);
