namespace SciFiLarpNetwork.Backend.Infrastructure.Devices.DeviceDocuments;

/// <param name="RegisteredBy">The recorded actor of the registration: the id of the administrator who issued the code.</param>
public sealed record DeviceDocument(
    Guid Id,
    string Name,
    string NormalizedName,
    IReadOnlyList<Guid> NetworkIds,
    DateTimeOffset RegisteredAtUtc,
    string? RegisteredBy)
{
    /// <summary>The device stream version, set by Marten for aggregate projection documents.</summary>
    public long Version { get; set; }
}
