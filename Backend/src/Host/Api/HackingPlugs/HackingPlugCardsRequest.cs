using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.HackingPlugs;

/// <param name="PlugIds">The plugs to print, in print order; a repeated identifier is printed once.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record HackingPlugCardsRequest([property: JsonRequired] IReadOnlyList<Guid> PlugIds);
