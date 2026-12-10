namespace SciFiLarpNetwork.Backend.Infrastructure.Devices.DeviceDocuments;

public sealed record DeviceDocument(Guid Id, string Name, string NormalizedName, IReadOnlyList<Guid> NetworkIds)
{
    /// <summary>The device stream version, set by Marten for aggregate projection documents.</summary>
    public long Version { get; set; }
}
