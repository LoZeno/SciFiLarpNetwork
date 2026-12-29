using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Domain.Hacking;

namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <param name="RequestId">The client request id; the same one again makes no second copy.</param>
/// <param name="Source">What is copied; it must be open in the breach.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record BreachCopyCreateRequest(
    [property: JsonRequired] Guid RequestId,
    [property: JsonRequired] HackingTarget Source,
    [property: JsonRequired] Guid SourceId);
