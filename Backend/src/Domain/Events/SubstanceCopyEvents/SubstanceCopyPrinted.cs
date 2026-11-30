namespace SciFiLarpNetwork.Backend.Domain.Events.SubstanceCopyEvents;

/// <summary>Starts a copy's stream. The copy identifier, written as 32 hexadecimal digits, is its printed QR code.</summary>
public sealed record SubstanceCopyPrinted(Guid CopyId, Guid SubstanceId, Guid PrintId, DateTimeOffset OccurredAtUtc);
