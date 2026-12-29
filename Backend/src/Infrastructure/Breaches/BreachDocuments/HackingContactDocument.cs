namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;

/// <summary>
/// When the server last heard from the page of a hacking session. It changes with every request, so it is a document of its
/// own and not an event, and it is stored so that a restart forgets nothing.
/// </summary>
/// <param name="Id">The hacking session.</param>
public sealed record HackingContactDocument(Guid Id, DateTimeOffset LastHeardAtUtc);
