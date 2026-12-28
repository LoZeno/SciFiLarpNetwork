using System.Globalization;
using System.Text.Json;
using SciFiLarpNetwork.Backend.Application.HackingLog;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.HackingLog;

/// <summary>Builds the Siren representation of the hacking log.</summary>
internal sealed class HackingLogResources(IApplicationText text, string pathBase)
{
    private string LogPath => $"{pathBase}/api/v1/hacking-log";

    /// <summary>The address of every entry about the datapad and what is in it.</summary>
    public string DatapadHref(Guid datapadId) => PageHref(new HackingLogQuery(AllEvents: true, DatapadId: datapadId), 1);

    public SirenEntity<HackingLogProperties> Entries(HackingLogPage page, HackingLogQuery query)
    {
        // The links name the event, so a list opened today stays on its event after the game day changes.
        var shown = query with { EventId = page.EventId, AllEvents = page.EventId is null };
        return new SirenEntity<HackingLogProperties>
        {
            Class = ["hacking-log"],
            Properties = new HackingLogProperties(
                text.GetLocalizedText("api.hackingLog"),
                text.GetLocalizedText("api.hackingLogDescription"),
                page.EventId,
                page.PageNumber,
                page.PageCount,
                page.TotalCount,
                page.Events),
            Entities =
            [
                .. page.Entries.Select(entry => new SirenSubEntity
                {
                    Rel = ["item"],
                    Class = ["hacking-log-entry"],
                    Properties = SirenJson.ToElement(entry)
                })
            ],
            Links = Links(page, shown),
            Actions = [FilterAction(shown)]
        };
    }

    private SirenAction FilterAction(HackingLogQuery query) =>
        new()
        {
            Name = "filter-hacking-log",
            Href = LogPath,
            Method = "GET",
            Title = text.GetLocalizedText("api.filterHackingLog"),
            Fields =
            [
                Field("eventId", "hidden", "hackingLog.event", query.EventId),
                Field("allEvents", "checkbox", "hackingLog.allEvents", query.AllEvents),
                Field("day", "date", "hackingLog.day", query.Day),
                Field("characterId", "hidden", "hackingLog.character", query.CharacterId),
                Field("gameMasters", "checkbox", "hackingLog.gameMasters", query.OnlyGameMasters),
                Field("networkId", "hidden", "hackingLog.network", query.NetworkId),
                Field("kind", "text", "hackingLog.kind", query.Kind),
                Field("search", "search", "hackingLog.searchTarget", query.Search),
                Field("datapadId", "hidden", "hackingTargets.datapad", query.DatapadId),
                Field("breachId", "hidden", "hackingLog.breach", query.BreachId)
            ]
        };

    private SirenLink[] Links(HackingLogPage page, HackingLogQuery query)
    {
        var links = new List<SirenLink>
        {
            new() { Rel = ["self"], Href = PageHref(query, page.PageNumber) },
            new() { Rel = [SirenRelations.First], Href = PageHref(query, 1) },
            new() { Rel = [SirenRelations.Last], Href = PageHref(query, page.PageCount) },
            new() { Rel = [SirenRelations.Characters], Href = $"{pathBase}/api/v1/characters" },
            new() { Rel = [SirenRelations.Networks], Href = $"{pathBase}/api/v1/networks" },
            new() { Rel = [SirenRelations.LiveUpdates], Href = $"{pathBase}{HackingLogHub.Path}" }
        };
        if (page.PageNumber > 1)
        {
            links.Add(new SirenLink { Rel = [SirenRelations.Previous], Href = PageHref(query, page.PageNumber - 1) });
        }

        if (page.PageNumber < page.PageCount)
        {
            links.Add(new SirenLink { Rel = [SirenRelations.Next], Href = PageHref(query, page.PageNumber + 1) });
        }

        return [.. links];
    }

    private string PageHref(HackingLogQuery query, int pageNumber)
    {
        (string Name, string? Value)[] parameters =
        [
            ("eventId", query.EventId?.ToString("D")),
            ("allEvents", query.AllEvents ? "true" : null),
            ("day", query.Day?.ToString("O", CultureInfo.InvariantCulture)),
            ("characterId", query.CharacterId?.ToString("D")),
            ("gameMasters", query.OnlyGameMasters ? "true" : null),
            ("networkId", query.NetworkId?.ToString("D")),
            ("kind", query.Kind is { } kind ? JsonNamingPolicy.CamelCase.ConvertName(kind.ToString()) : null),
            ("search", string.IsNullOrWhiteSpace(query.Search) ? null : Uri.EscapeDataString(query.Search.Trim())),
            ("datapadId", query.DatapadId?.ToString("D")),
            ("breachId", query.BreachId?.ToString("D")),
            ("page", pageNumber > 1 ? pageNumber.ToString(CultureInfo.InvariantCulture) : null)
        ];
        string[] given =
        [
            .. parameters.Where(parameter => parameter.Value is not null)
                .Select(parameter => $"{parameter.Name}={parameter.Value}")
        ];
        return given.Length == 0 ? LogPath : $"{LogPath}?{string.Join('&', given)}";
    }

    private SirenField Field<T>(string name, string type, string titleKey, T? value) =>
        new()
        {
            Name = name,
            Type = type,
            Title = text.GetLocalizedText(titleKey),
            Value = value is null ? null : SirenJson.ToElement(value)
        };
}
