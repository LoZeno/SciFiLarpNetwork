using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Application.HackingLog;
using SciFiLarpNetwork.Backend.Domain.HackingLog;

namespace SciFiLarpNetwork.Backend.Api.HackingLog;

/// <summary>The query string of the hacking log; <see cref="HackingLogQuery"/> explains each filter.</summary>
public sealed class HackingLogFilter
{
    [FromQuery(Name = "eventId")]
    public Guid? EventId { get; init; }

    [FromQuery(Name = "allEvents")]
    public bool? AllEvents { get; init; }

    [FromQuery(Name = "day")]
    public DateOnly? Day { get; init; }

    [FromQuery(Name = "characterId")]
    public Guid? CharacterId { get; init; }

    [FromQuery(Name = "gameMasters")]
    public bool? GameMasters { get; init; }

    [FromQuery(Name = "networkId")]
    public Guid? NetworkId { get; init; }

    [FromQuery(Name = "kind")]
    public HackingLogEntryKind? Kind { get; init; }

    [FromQuery(Name = "search")]
    public string? Search { get; init; }

    [FromQuery(Name = "datapadId")]
    public Guid? DatapadId { get; init; }

    [FromQuery(Name = "breachId")]
    public Guid? BreachId { get; init; }

    [FromQuery(Name = "page"), Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    public HackingLogQuery ToQuery() =>
        new(EventId, AllEvents ?? false, Day, CharacterId, GameMasters ?? false, NetworkId, Kind, Search, DatapadId, BreachId, Page);
}
