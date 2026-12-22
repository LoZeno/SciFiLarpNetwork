namespace SciFiLarpNetwork.Backend.Application.Storages;

/// <param name="ParentFolderId">The folder to add it to; <see langword="null"/> for the top of the Storage.</param>
/// <param name="Name">The folder name or file title as typed.</param>
/// <param name="Body">The file body as typed; <see langword="null"/> for a folder.</param>
public sealed record NewStorageItem(Guid? ParentFolderId, string? Name, string? Body = null);
