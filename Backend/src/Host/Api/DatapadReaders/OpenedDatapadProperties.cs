namespace SciFiLarpNetwork.Backend.Api.DatapadReaders;

/// <param name="IsProtected">Whether the datapad needs hacking; it then lists no folders or files.</param>
/// <param name="IsReadWrite">Whether players may delete what is open to them (SPEC-66).</param>
public sealed record OpenedDatapadProperties(Guid OpeningId, string Name, bool IsProtected, bool IsReadWrite);
