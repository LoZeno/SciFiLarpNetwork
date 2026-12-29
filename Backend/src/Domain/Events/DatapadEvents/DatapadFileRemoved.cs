using SciFiLarpNetwork.Backend.Domain.Datapads;

namespace SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;

/// <param name="Title">The title when it was removed, for the hacking log; <see langword="null"/> in events stored before SPEC-66.</param>
/// <param name="Player">The player who deleted it; <see langword="null"/> when a game master removed it.</param>
public sealed record DatapadFileRemoved(
    Guid DatapadId,
    Guid FileId,
    string? Title,
    DatapadPlayer? Player,
    DateTimeOffset OccurredAtUtc);
