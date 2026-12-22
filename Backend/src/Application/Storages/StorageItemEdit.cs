namespace SciFiLarpNetwork.Backend.Application.Storages;

/// <param name="ExpectedVersion">The version of the folder or file the edit is based on.</param>
/// <param name="Name">The new folder name or file title as typed.</param>
/// <param name="Body">The new file body as typed; <see langword="null"/> for a folder.</param>
public sealed record StorageItemEdit(long ExpectedVersion, string? Name, string? Body = null);
