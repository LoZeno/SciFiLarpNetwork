namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <param name="ParentFolderId">The folder to place it in; <see langword="null"/> for the top of the datapad.</param>
public sealed record DatapadFolderDefinition(Guid? ParentFolderId, string? Name, int EncryptionLevel);
