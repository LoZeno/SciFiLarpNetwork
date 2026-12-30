using SciFiLarpNetwork.Backend.Domain.Storages;

namespace SciFiLarpNetwork.Backend.Application.Storages;

/// <summary>
/// What <b>Save to Storage</b> copies. The caller reads it from a source the player may read, never from the request, so
/// its pictures and videos, placed by game masters, are kept.
/// </summary>
/// <param name="LowestStorageLevel">
/// The level the Storage must have at least: that of the source, or 0 once the player accepted a less protected copy.
/// </param>
public sealed record StorageCopy(string Title, string Body, StorageCopySource Source, int LowestStorageLevel);
