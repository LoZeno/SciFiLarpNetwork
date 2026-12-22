using SciFiLarpNetwork.Backend.Domain.Storages;

namespace SciFiLarpNetwork.Backend.Application.Storages;

/// <summary>
/// What <b>Save to Storage</b> copies. The caller reads it from a source the player may read, never from the request, so
/// its pictures and videos, placed by game masters, are kept.
/// </summary>
public sealed record StorageCopy(string Title, string Body, StorageCopySource Source);
