using SciFiLarpNetwork.Backend.Api.ContentBodies;

namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <summary>An open message of a breached inbox. Its attachments are embedded entities.</summary>
/// <param name="PlaceId">The message in this view of this inbox.</param>
/// <param name="Addresses">The sender of a received message, or the recipients of a sent one as they were given.</param>
public sealed record OpenBreachMessageProperties(
    Guid PlaceId,
    string Title,
    IReadOnlyList<string> Addresses,
    DateTimeOffset SentAtUtc,
    bool IsHidden,
    IReadOnlyList<ContentBlockProperties> BodyBlocks);
