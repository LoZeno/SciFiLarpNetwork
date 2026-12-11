namespace SciFiLarpNetwork.Backend.Infrastructure.Devices.DeviceDocuments;

/// <param name="IssuedBy">The recorded actor who issued the code: an administrator account id.</param>
public sealed record RegistrationCodeDocument(
    Guid Id,
    IReadOnlyList<Guid> NetworkIds,
    string? IssuedBy,
    DateTimeOffset IssuedAtUtc,
    DateTimeOffset ExpiresAtUtc,
    RegistrationCodeState State)
{
    /// <summary>The code stream version, set by Marten for aggregate projection documents.</summary>
    public long Version { get; set; }
}
