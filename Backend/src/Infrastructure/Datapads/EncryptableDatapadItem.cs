using SciFiLarpNetwork.Backend.Domain.Hacking;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads;

/// <summary>A datapad, or a folder or file in it, that is open to a character.</summary>
/// <param name="Level">Its own level.</param>
/// <param name="EffectiveLevel">The highest level on its path, which an encryption must exceed.</param>
internal sealed record EncryptableDatapadItem(
    HackingTarget Kind,
    Guid Id,
    string Name,
    int Level,
    int EffectiveLevel,
    long Version)
{
    /// <returns><see langword="null"/> for something unknown, removed, or locked for the character.</returns>
    public static EncryptableDatapadItem? Find(DatapadAccess access, Guid itemId)
    {
        if (access.Find(itemId) is not { IsOpen: true } open)
        {
            return null;
        }

        var datapad = access.Datapad;
        if (datapad.Id == itemId)
        {
            return Create(HackingTarget.Datapad, datapad.Name, datapad.DetailsVersion);
        }

        if (datapad.Folders.FirstOrDefault(folder => folder.Id == itemId) is { } folder)
        {
            return Create(HackingTarget.DatapadFolder, folder.Name, folder.Version);
        }

        var file = datapad.Files.Single(file => file.Id == itemId);
        return Create(HackingTarget.DatapadFile, file.Title, file.Version);

        EncryptableDatapadItem Create(HackingTarget kind, string name, long version) =>
            new(kind, itemId, name, open.Level, open.EffectiveLevel, version);
    }
}
