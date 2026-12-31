using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <param name="Body">The body as typed so far.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record BreachStoryBodyPreviewRequest(string? Body);
