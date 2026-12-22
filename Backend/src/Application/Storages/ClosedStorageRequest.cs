namespace SciFiLarpNetwork.Backend.Application.Storages;

/// <param name="First">What the closed request had saved; <see langword="null"/> when it changed nothing and now never will.</param>
public sealed record ClosedStorageRequest(SavedStorageItem? First);
