namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <summary>
/// The player reading a datapad. The caller takes every value from the character session, never from the request.
/// </summary>
/// <param name="NetworkId">The signed-in network, whose Storage receives saved files.</param>
public sealed record DatapadReader(Guid CharacterSessionId, Guid CharacterId, Guid NetworkId);
