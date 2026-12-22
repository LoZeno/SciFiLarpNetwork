namespace SciFiLarpNetwork.Backend.Domain.Storages;

/// <param name="SourceId">The message, attachment or datapad file the copy was made from.</param>
public sealed record StorageCopySource(StorageCopySourceKind Kind, Guid SourceId);
