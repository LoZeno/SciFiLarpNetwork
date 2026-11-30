namespace SciFiLarpNetwork.Backend.Domain.Events.SubstanceEvents;

/// <summary>Records the substance's picture by reference; the bytes are stored in the media folder.</summary>
public sealed record SubstanceImageSet(
    Guid SubstanceId,
    Guid ImageId,
    string MediaType,
    int ByteCount,
    DateTimeOffset OccurredAtUtc);
