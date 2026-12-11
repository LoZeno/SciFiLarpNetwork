namespace SciFiLarpNetwork.Backend.Infrastructure.AccessCards.AccessCardDocuments;

/// <summary>The current access code of one character at one event; its code hash is kept apart, in
/// <see cref="AccessCodeSecretDocument"/>.</summary>
/// <param name="IssuedBy">The recorded actor who printed the current card: an administrator account id.</param>
public sealed record AccessCodeDocument(
    Guid Id,
    Guid EventId,
    Guid CharacterId,
    string? IssuedBy,
    DateTimeOffset IssuedAtUtc)
{
    /// <summary>The stream version, set by Marten for aggregate projection documents.</summary>
    public long Version { get; set; }
}
