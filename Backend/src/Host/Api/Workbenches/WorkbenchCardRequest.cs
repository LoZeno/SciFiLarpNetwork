using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.Workbenches;

/// <param name="Code">The QR code or the printed code of a card; any other text is answered like an unknown code.</param>
/// <param name="BenchCardIds">The cards already on the bench; none when omitted.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record WorkbenchCardRequest(string? Code, IReadOnlyList<Guid>? BenchCardIds);
