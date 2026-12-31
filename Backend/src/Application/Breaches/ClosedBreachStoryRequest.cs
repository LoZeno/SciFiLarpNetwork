namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <summary>The answer to closing a client request id.</summary>
/// <param name="FirstResult">What the request saved, or <see langword="null"/> when it saved nothing and now never will.</param>
public sealed record ClosedBreachStoryRequest(SavedBreachStory? FirstResult);
