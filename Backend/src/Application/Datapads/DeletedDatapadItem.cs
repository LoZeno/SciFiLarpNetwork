namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <summary>A folder or file that players or game masters deleted from a datapad.</summary>
/// <param name="ParentFolderId">The folder it was in, which may be deleted too; <see langword="null"/> at the top.</param>
/// <param name="EncryptionLevel">Its own level, which a restore keeps.</param>
/// <param name="DeletedEffectiveLevel">The highest level on the path to it when it was deleted.</param>
/// <param name="RestoredEffectiveLevel">The highest level on the path to it if it were restored now.</param>
/// <param name="DeletedByCharacter">The name of the character who deleted it, when a player did.</param>
/// <param name="DeletedByAdministrator">The user name of the administrator who removed it, when one did.</param>
/// <param name="Version">The version a restore must be based on.</param>
public sealed record DeletedDatapadItem(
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
    long Version);
