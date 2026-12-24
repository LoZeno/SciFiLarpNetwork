namespace SciFiLarpNetwork.Backend.Api.DatapadReaders;

/// <param name="IsProtected">Whether the datapad needs hacking; it then lists no folders or files.</param>
public sealed record OpenedDatapadProperties(Guid OpeningId, string Name, bool IsProtected);
