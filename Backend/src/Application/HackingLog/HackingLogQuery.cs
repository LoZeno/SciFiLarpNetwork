using SciFiLarpNetwork.Backend.Domain.HackingLog;

namespace SciFiLarpNetwork.Backend.Application.HackingLog;

/// <summary>Which entries to list. Every filter that is set must match.</summary>
/// <param name="EventId">
/// Keeps the entries of the game days of this event. When it is <see langword="null"/> and <paramref name="AllEvents"/> is not
/// set, the event of the current game day is used or, without one, the last event before it.
/// </param>
/// <param name="AllEvents">Lists the entries of every time, also outside events.</param>
/// <param name="Day">Keeps the entries of this game day.</param>
/// <param name="CharacterId">Keeps the entries this character made or that are about them.</param>
/// <param name="OnlyGameMasters">Keeps the entries that a game master made.</param>
/// <param name="Search">Keeps the targets with this text in their name.</param>
/// <param name="DatapadId">Keeps the entries about this datapad and what is in it.</param>
/// <param name="BreachId">Keeps the entries of one network breach.</param>
public sealed record HackingLogQuery(
    Guid? EventId = null,
    bool AllEvents = false,
    DateOnly? Day = null,
    Guid? CharacterId = null,
    bool OnlyGameMasters = false,
    Guid? NetworkId = null,
    HackingLogEntryKind? Kind = null,
    string? Search = null,
    Guid? DatapadId = null,
    Guid? BreachId = null,
    int PageNumber = 1);
