namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <param name="ItemId">The folder or file the closed request deleted; <see langword="null"/> when it deleted nothing.</param>
public sealed record ClosedDatapadDeletion(Guid? ItemId);
