namespace SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;

/// <summary>The hacker's screen showed the text of a hacked file decoding, which happens once in a breach.</summary>
public sealed record BreachFileDecoded(Guid BreachId, Guid FileId, DateTimeOffset OccurredAtUtc);
