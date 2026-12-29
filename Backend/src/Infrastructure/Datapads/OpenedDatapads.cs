using SciFiLarpNetwork.Backend.Application.Datapads;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads;

/// <summary>Reduces a datapad to what a player who opened it may see, by the gate rule of SPEC-37.</summary>
internal static class OpenedDatapads
{
    /// <param name="showLevels">Whether locks say their level.</param>
    public static OpenedDatapad Read(DatapadAccess access, Guid openingId, bool showLevels = false)
    {
        var datapad = access.Datapad;
        return new OpenedDatapad(
            openingId,
            datapad.Id,
            datapad.Name,
            IsLocked(datapad.Id),
            datapad.IsReadWrite,
            LevelOf(datapad.Id),
            [
                .. datapad.Folders.Where(folder => access.Find(folder.Id) is not null).Select(folder => new OpenedDatapadFolder(
                    folder.Id, folder.ParentFolderId, folder.Name, IsLocked(folder.Id), LevelOf(folder.Id), folder.CreatedAtUtc,
                    VersionOf(folder.Id, folder.Version)))
            ],
            [
                .. datapad.Files.Where(file => access.Find(file.Id) is not null).Select(file => new OpenedDatapadFile(
                    file.Id, file.ParentFolderId, file.Title, IsLocked(file.Id), LevelOf(file.Id), file.CreatedAtUtc,
                    VersionOf(file.Id, file.Version)))
            ]);

        bool IsLocked(Guid itemId) => access.Find(itemId) is not { IsOpen: true };

        long? VersionOf(Guid itemId, long version) => IsLocked(itemId) ? null : version;

        int? LevelOf(Guid itemId) => showLevels && access.Find(itemId) is { IsOpen: false } locked ? locked.Level : null;
    }
}
