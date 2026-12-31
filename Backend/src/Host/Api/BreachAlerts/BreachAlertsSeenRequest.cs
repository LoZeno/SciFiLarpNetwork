using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.BreachAlerts;

/// <param name="AlertIds">The alerts the player saw. One that came meanwhile is not among them, and stays new.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record BreachAlertsSeenRequest([property: JsonRequired] IReadOnlyList<Guid> AlertIds);
