namespace SciFiLarpNetwork.Backend.Application.AccessCards;

/// <summary>One printing of a character's access card for an event; printing the card again gives a new version.</summary>
/// <param name="AccessCodeId">The id of the character's access-code stream for the event.</param>
/// <param name="Version">The stream version of this printing.</param>
public sealed record PrintedAccessCard(Guid AccessCodeId, long Version);
