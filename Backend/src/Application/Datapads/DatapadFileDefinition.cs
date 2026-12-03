namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <param name="ParentFolderId">The folder to place it in; <see langword="null"/> for the top of the datapad.</param>
/// <param name="Body">The content Markdown body, stored exactly as typed.</param>
public sealed record DatapadFileDefinition(Guid? ParentFolderId, string? Title, string? Body, int EncryptionLevel);
