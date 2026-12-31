using SciFiLarpNetwork.Backend.Api.ContentBodies;

namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <summary>An open file of a breached Storage.</summary>
public sealed record OpenBreachFileProperties(
    Guid FileId,
    string Title,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset ChangedAtUtc,
    IReadOnlyList<ContentBlockProperties> BodyBlocks);
