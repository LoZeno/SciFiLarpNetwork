using SciFiLarpNetwork.Backend.Domain.ContentTrees;
using SciFiLarpNetwork.Backend.Domain.Datapads;
using SciFiLarpNetwork.Backend.Domain.Identifiers;

namespace SciFiLarpNetwork.Backend.Domain.Storages;

/// <summary>
/// Rules of a character's Storage on one network (WEBFORM-08). Folder names and file titles follow the
/// <see cref="ContentTree"/> rules, and file bodies the datapad file body rules, so every datapad file and message fits in a
/// Storage file.
/// </summary>
public static class StorageRules
{
    public const int MaximumBodyLength = DatapadTexts.MaximumBodyLength;
    public const int MaximumMediaPerFile = DatapadTexts.MaximumMediaPerFile;

    /// <summary>
    /// How many removed folders and, apart, files a Storage remembers, newest first, so a change to one removed on another
    /// device says so. A change to one removed before those answers that it is not found.
    /// </summary>
    public const int RemovedIdsKept = 200;

    private static readonly Guid StreamNamespace = new("5a0e3c2b-8f61-4d7a-9c44-2b1e7f0d6a93");

    /// <summary>
    /// The stream of the character's Storage on the network. It is made from both identifiers, so two first uses at the
    /// same moment start the same stream and only one of them commits. It is never shown: players and hackers see the
    /// Storage's own random identifier.
    /// </summary>
    public static Guid StreamId(Guid characterId, Guid networkId) =>
        NameBasedIds.Create(StreamNamespace, $"{characterId:D}/{networkId:D}");

    /// <summary>Required, up to 20,000 characters, not only whitespace, and without U+0000.</summary>
    public static bool IsValidBody(string? body) => DatapadTexts.IsValidBody(body);

    /// <summary>
    /// The title of a copy saved to the top of a Storage: its source's title, or, when that is used there, the first free
    /// suffix <c> (2)</c>, <c> (3)</c> and so on, with the title shortened so the whole stays within
    /// <see cref="ContentTree.MaximumNameLength"/> characters.
    /// </summary>
    /// <param name="usedNames">The normalized names of the current folders and files at the top of the Storage.</param>
    public static string CopyTitle(string title, IReadOnlySet<string> usedNames)
    {
        var source = Shorten(title.Trim(), ContentTree.MaximumNameLength);
        var candidate = source;
        for (var number = 2; usedNames.Contains(ContentTree.Normalize(candidate)); number++)
        {
            var suffix = $" ({number})";
            candidate = Shorten(source, ContentTree.MaximumNameLength - suffix.Length).TrimEnd() + suffix;
        }

        return candidate;
    }

    /// <summary>Cuts <paramref name="text"/> to <paramref name="length"/> characters without splitting a surrogate pair.</summary>
    private static string Shorten(string text, int length)
    {
        if (text.Length <= length)
        {
            return text;
        }

        return char.IsHighSurrogate(text[length - 1]) ? text[..(length - 1)] : text[..length];
    }
}
