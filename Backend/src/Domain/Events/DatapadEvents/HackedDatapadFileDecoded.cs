namespace SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;

/// <summary>A character saw a hacked file's text decode, which happens once for each file (SPEC-37).</summary>
public sealed record HackedDatapadFileDecoded(Guid CharacterId, Guid DatapadId, Guid FileId, DateTimeOffset OccurredAtUtc);
