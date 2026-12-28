namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;

/// <summary>What one character did to one datapad by hacking.</summary>
/// <param name="Hacks">The successes; one that no longer counts is dropped when the next one is saved.</param>
/// <param name="DecodedFileIds">The hacked files whose text the character has seen decode.</param>
public sealed record DatapadAccessDocument(
    Guid Id,
    Guid CharacterId,
    Guid DatapadId,
    StoredDatapadHack[] Hacks,
    Guid[] DecodedFileIds);
