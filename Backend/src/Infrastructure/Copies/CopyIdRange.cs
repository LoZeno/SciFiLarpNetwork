namespace SciFiLarpNetwork.Backend.Infrastructure.Copies;

/// <summary>The copy identifiers that share a printed code; both ends are included.</summary>
internal sealed record CopyIdRange(Guid First, Guid Last);
