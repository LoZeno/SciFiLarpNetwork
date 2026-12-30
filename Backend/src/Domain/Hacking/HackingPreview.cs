using SciFiLarpNetwork.Backend.Domain.Encryption;
using SciFiLarpNetwork.Backend.Domain.GameSettings;

namespace SciFiLarpNetwork.Backend.Domain.Hacking;

/// <summary>Shows administrators what hacking settings give before they save them (SPEC-26, SPEC-73).</summary>
public static class HackingPreview
{
    public const int HighestLevel = 8;
    public const int SmallFolderFiles = 10;
    public const int LargeFolderFiles = 50;

    private static readonly EncryptionScope OneFile = EncryptionScope.OneItem(level: 0);
    private static readonly EncryptionScope SmallFolder = FolderWith(SmallFolderFiles);
    private static readonly EncryptionScope LargeFolder = FolderWith(LargeFolderFiles);

    public static IReadOnlyList<HackingPreviewRow> Of(HackingSettings settings) =>
        [.. Enumerable.Range(1, HighestLevel).Select(level => Row(settings, level))];

    private static HackingPreviewRow Row(HackingSettings settings, int level)
    {
        var fileSeconds = EncryptionEffort.Seconds(settings, OneFile, level);
        return new HackingPreviewRow(
            level,
            HackingRules.RequiredHits(settings, level),
            HackingRules.CooldownSeconds(settings, level),
            HackingRules.DurationSeconds(settings, level),
            EncryptionEffort.Keys(settings, fileSeconds),
            fileSeconds,
            EncryptionEffort.Seconds(settings, SmallFolder, level),
            EncryptionEffort.Seconds(settings, LargeFolder, level));
    }

    private static EncryptionScope FolderWith(int files) => EncryptionScope.Folder(level: 0, Enumerable.Repeat(0, files));
}
