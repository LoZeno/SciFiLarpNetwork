namespace SciFiLarpNetwork.Management.Api.Datapads;

/// <summary>A folder or file that a player or an administrator deleted from a datapad.</summary>
/// <param name="ParentFolderId">The folder it was in, which may be deleted too; <see langword="null"/> at the top.</param>
/// <param name="DeletedEffectiveLevel">The highest level on the path to it when it was deleted.</param>
/// <param name="RestoredEffectiveLevel">The highest level on the path to it if it were restored now.</param>
/// <param name="Version">The version a restore must be based on.</param>
internal sealed record DeletedDatapadItemProperties(
    Guid ItemId,
    bool IsFolder,
    Guid? ParentFolderId,
    string Name,
    int EncryptionLevel,
    int DeletedEffectiveLevel,
    int RestoredEffectiveLevel,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset DeletedAtUtc,
    string? DeletedByCharacter,
    string? DeletedByAdministrator,
    long Version)
{
    public string? DeletedBy => DeletedByCharacter ?? DeletedByAdministrator;

    /// <summary>Whether a restore now would leave it less protected than it was, which needs its own confirmation.</summary>
    public bool RestoreLowersLevel => RestoredEffectiveLevel < DeletedEffectiveLevel;
}
