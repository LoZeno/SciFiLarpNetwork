namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads;

/// <summary>What a character reached a datapad with: exactly one of the access code and the card is set.</summary>
/// <param name="AccessCode">In its stored form.</param>
/// <param name="CopyId">The scanned card.</param>
public sealed record DatapadKey(Guid DatapadId, string? AccessCode, Guid? CopyId);
