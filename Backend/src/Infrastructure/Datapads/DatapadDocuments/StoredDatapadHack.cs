namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;

/// <param name="ItemId">The datapad itself, or the folder or file.</param>
/// <param name="DatapadVersion">The version of the datapad whose level was beaten.</param>
public sealed record StoredDatapadHack(Guid ItemId, long DatapadVersion, DateTimeOffset OpenUntilUtc);
