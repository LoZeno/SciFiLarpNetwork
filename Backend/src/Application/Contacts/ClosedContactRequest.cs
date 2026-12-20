namespace SciFiLarpNetwork.Backend.Application.Contacts;

/// <summary>The answer to closing a client request id.</summary>
/// <param name="FirstResult">What the request saved, or <see langword="null"/> when it saved nothing and now never will.</param>
public sealed record ClosedContactRequest(SavedContact? FirstResult);
