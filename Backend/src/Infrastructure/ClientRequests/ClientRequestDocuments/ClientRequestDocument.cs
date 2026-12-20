namespace SciFiLarpNetwork.Backend.Infrastructure.ClientRequests.ClientRequestDocuments;

/// <summary>
/// The first result of a client request, kept for <see cref="ClientRequestCleanup.KeptFor"/>. It never holds the
/// request's own text.
/// </summary>
/// <param name="Id">A hash of who sent the request, the action, and the request id.</param>
/// <param name="Fingerprint">
/// A keyed hash of the content. Its key is the request id, which is not stored, so the content cannot be guessed from
/// it. <see langword="null"/> for a cancelled id.
/// </param>
/// <param name="RecordId">The record the request changed.</param>
/// <param name="RecordVersion">The record's version after the change.</param>
public sealed record ClientRequestDocument(
    string Id,
    ClientRequestState State,
    string? Fingerprint,
    Guid? RecordId,
    long? RecordVersion,
    DateTimeOffset SavedAtUtc);
