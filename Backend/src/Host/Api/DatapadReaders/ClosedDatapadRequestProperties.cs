namespace SciFiLarpNetwork.Backend.Api.DatapadReaders;

/// <param name="Succeeded">Whether the closed request had deleted something; if not, it never will.</param>
/// <param name="ItemId">The folder or file it deleted, when it succeeded.</param>
public sealed record ClosedDatapadRequestProperties(bool Succeeded, Guid? ItemId);
