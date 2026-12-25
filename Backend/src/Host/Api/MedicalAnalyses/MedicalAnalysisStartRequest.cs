using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.MedicalAnalyses;

/// <param name="RequestId">The client request id; the same one again returns the first analysis.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record MedicalAnalysisStartRequest([property: JsonRequired] Guid RequestId, string? SampleCode);
