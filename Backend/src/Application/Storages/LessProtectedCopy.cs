namespace SciFiLarpNetwork.Backend.Application.Storages;

/// <summary>
/// What <b>Save to Storage</b> warns about: the copy, which only has the level of the Storage, is less protected than its
/// source (SPEC-69).
/// </summary>
/// <param name="LevelBefore">The effective level of the source; <see langword="null"/> when the player may not see it.</param>
/// <param name="LevelAfter">The level of the Storage; <see langword="null"/> together with <paramref name="LevelBefore"/>.</param>
public sealed record LessProtectedCopy(int? LevelBefore, int? LevelAfter)
{
    /// <returns><see langword="null"/> when the copy is as protected as its source, or more.</returns>
    public static LessProtectedCopy? Of(int sourceLevel, int storageLevel, bool showsLevels = true) =>
        sourceLevel <= storageLevel ? null
        : showsLevels ? new LessProtectedCopy(sourceLevel, storageLevel)
        : new LessProtectedCopy(null, null);
}
