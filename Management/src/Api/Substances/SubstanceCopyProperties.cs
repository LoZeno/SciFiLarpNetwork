namespace SciFiLarpNetwork.Management.Api.Substances;

internal sealed record SubstanceCopyProperties(
    Guid CopyId,
    string QrCode,
    Guid SubstanceId,
    Guid PrintId,
    DateTimeOffset PrintedAtUtc,
    string? PrintedBy,
    bool IsActive,
    DateTimeOffset? ChangedAtUtc,
    string? ChangedBy);
