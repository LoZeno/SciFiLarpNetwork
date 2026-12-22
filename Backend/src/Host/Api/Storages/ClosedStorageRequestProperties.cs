namespace SciFiLarpNetwork.Backend.Api.Storages;

/// <param name="Succeeded">Whether the closed request had been carried out; if not, it never will be.</param>
/// <param name="ItemId">The folder or file it changed, when it succeeded.</param>
/// <param name="Version">That item's version after it, when it succeeded.</param>
public sealed record ClosedStorageRequestProperties(bool Succeeded, Guid? ItemId, long? Version);
