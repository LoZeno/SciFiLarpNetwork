namespace SciFiLarpNetwork.Backend.Api.Contacts;

/// <param name="Succeeded">Whether the closed request had been carried out; if not, it never will be.</param>
/// <param name="ContactId">The contact it changed, when it succeeded.</param>
/// <param name="Version">That contact's version after it, when it succeeded.</param>
public sealed record ClosedContactRequestProperties(bool Succeeded, Guid? ContactId, long? Version);
