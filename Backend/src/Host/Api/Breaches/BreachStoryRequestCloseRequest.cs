using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <param name="RequestId">The client request id whose answer never arrived.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record BreachStoryRequestCloseRequest([property: JsonRequired] Guid RequestId);
