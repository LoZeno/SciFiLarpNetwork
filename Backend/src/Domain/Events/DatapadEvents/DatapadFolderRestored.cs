namespace SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;

/// <summary>An administrator brought a removed folder back (SPEC-66). It records every value the folder has again.</summary>
/// <param name="ParentFolderId">Its folder, or <see langword="null"/> when that is gone or it was at the top.</param>
/// <param name="Name">Its name, with a number when another folder or file took the name meanwhile.</param>
public sealed record DatapadFolderRestored(
    Guid DatapadId,
    Guid FolderId,
    Guid? ParentFolderId,
    string Name,
    string NormalizedName,
    int EncryptionLevel,
    DateTimeOffset OccurredAtUtc);
