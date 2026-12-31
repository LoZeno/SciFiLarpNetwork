namespace SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;

/// <summary>The hacker's screen showed the text of a hacked file or message decoding, which happens once in a breach.</summary>
/// <param name="FileId">The file, or the message in one view of one inbox.</param>
public sealed record BreachFileDecoded(Guid BreachId, Guid FileId, DateTimeOffset OccurredAtUtc);
