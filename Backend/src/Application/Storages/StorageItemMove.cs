namespace SciFiLarpNetwork.Backend.Application.Storages;

/// <param name="ExpectedVersion">The version of the folder or file the player saw.</param>
/// <param name="ParentFolderId">The folder to move into; <see langword="null"/> for the top of the Storage.</param>
/// <param name="LevelBefore">The effective level of the item, the highest on its path, as the player saw it.</param>
/// <param name="LevelAfter">Its effective level after the move, as the player saw it.</param>
public sealed record StorageItemMove(long ExpectedVersion, Guid? ParentFolderId, int LevelBefore, int LevelAfter);
