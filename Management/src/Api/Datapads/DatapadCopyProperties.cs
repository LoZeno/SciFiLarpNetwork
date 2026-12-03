namespace SciFiLarpNetwork.Management.Api.Datapads;

internal sealed record DatapadCopyProperties(
    Guid CopyId,
    string QrCode,
    Guid DatapadId,
    Guid PrintId,
    DateTimeOffset PrintedAtUtc,
    string? PrintedBy,
    bool IsActive,
    DateTimeOffset? ChangedAtUtc,
    string? ChangedBy);
