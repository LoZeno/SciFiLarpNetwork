namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;

/// <summary>How a folder or file left the datapad.</summary>
/// <param name="CharacterId">The character who deleted it; <see langword="null"/> when a game master did.</param>
/// <param name="AdministratorId">The recorded actor, when a game master removed it.</param>
/// <param name="EffectiveLevel">The highest level on the path to it at that moment, the datapad's included.</param>
public sealed record StoredDatapadRemoval(
    DateTimeOffset RemovedAtUtc,
    Guid? CharacterId,
    string? AdministratorId,
    int EffectiveLevel);
