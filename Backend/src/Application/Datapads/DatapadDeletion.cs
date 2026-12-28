namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <param name="RequestId">The client request id.</param>
/// <param name="IsFolder">Whether the item is a folder; otherwise it is a file.</param>
/// <param name="Version">The version of the folder or file the player saw.</param>
public sealed record DatapadDeletion(Guid RequestId, Guid OpeningId, bool IsFolder, Guid ItemId, long Version);
