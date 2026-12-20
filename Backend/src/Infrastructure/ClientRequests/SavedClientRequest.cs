namespace SciFiLarpNetwork.Backend.Infrastructure.ClientRequests;

/// <summary>The record a client request changed, and its version after that change.</summary>
internal sealed record SavedClientRequest(Guid RecordId, long RecordVersion);
