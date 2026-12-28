namespace SciFiLarpNetwork.Backend.Domain.Datapads;

/// <summary>The character who changed a datapad, and where they were signed in (SPEC-66).</summary>
public sealed record DatapadPlayer(Guid CharacterId, Guid NetworkId, Guid DeviceId);
