namespace SciFiLarpNetwork.Backend.Domain.Encryption;

/// <summary>What an encryption covers, as far as its time depends on it (SPEC-73).</summary>
/// <param name="NodeLevel">The effective level now of what is encrypted: the highest level on its path.</param>
/// <param name="Items">
/// The effective levels of all files or messages inside, at any depth; empty for a single file or message.
/// </param>
public sealed record EncryptionScope(EncryptionScopeKind Kind, int NodeLevel, IReadOnlyList<EncryptionLevelCount> Items)
{
    public static EncryptionScope OneItem(int level) => new(EncryptionScopeKind.OneItem, level, []);

    public static EncryptionScope Folder(int level, IEnumerable<int> fileLevels) =>
        new(EncryptionScopeKind.Folder, level, Counted(fileLevels));

    public static EncryptionScope Whole(int level, IEnumerable<int> itemLevels) =>
        new(EncryptionScopeKind.Whole, level, Counted(itemLevels));

    private static EncryptionLevelCount[] Counted(IEnumerable<int> levels) =>
        [.. levels.CountBy(level => level).OrderBy(count => count.Key).Select(count => new EncryptionLevelCount(count.Key, count.Value))];
}
