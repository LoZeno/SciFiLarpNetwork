using System.Globalization;
using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Api.HackingLog;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.HackingLog;

/// <summary>
/// An in-memory hacking log that filters and pages as the backend does and answers with the same Siren shape. It has two
/// events, two networks and three characters, one of them archived.
/// </summary>
internal sealed class FakeHackingLogApi : IManagementApiClient
{
    public const string LogHref = "/api/v1/hacking-log";
    public const string LiveHref = "/api/v1/hacking-log/live";
    public static readonly Guid CurrentEventId = Guid.Parse("11111111-0000-0000-0000-000000000001");
    public static readonly Guid EarlierEventId = Guid.Parse("11111111-0000-0000-0000-000000000002");
    public static readonly Guid KiraId = Guid.Parse("22222222-0000-0000-0000-000000000001");
    public static readonly Guid VosId = Guid.Parse("22222222-0000-0000-0000-000000000002");
    public static readonly Guid CivilianId = Guid.Parse("33333333-0000-0000-0000-000000000001");
    public static readonly Guid MilitaryId = Guid.Parse("33333333-0000-0000-0000-000000000002");
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static readonly (Guid Id, int Number, string Name, bool IsArchived)[] Characters =
        [(KiraId, 1, "Kira", false), (VosId, 2, "Vos", false), (Guid.Parse("22222222-0000-0000-0000-000000000003"), 3, "Ruk", true)];

    private static readonly string[] CurrentEventDays = ["2026-12-04", "2026-12-05"];
    private static readonly string[] EarlierEventDays = ["2026-04-10"];

    private static readonly string[] FilterNames =
        ["eventId", "allEvents", "day", "characterId", "gameMasters", "networkId", "kind", "search", "datapadId", "breachId"];

    private HackingLogLiveHandlers? _handlers;

    /// <summary>The entries, the newest first.</summary>
    public List<FakeHackingLogEntry> Entries { get; } = [];

    public bool HasEvents { get; init; } = true;

    public int PageSize { get; init; } = 50;

    public int CharacterPageSize { get; init; } = 50;

    public string MilitaryName { get; init; } = "Military net";

    public Exception? ListenFailure { get; init; }

    public string? ListeningTo { get; private set; }

    /// <summary>Thrown by every read, when set.</summary>
    public Exception? ReadFailure { get; set; }

    /// <summary>Holds the answers to log requests until the task ends.</summary>
    public Task LogDelay { get; set; } = Task.CompletedTask;

    /// <summary>The query of the last log request.</summary>
    public Dictionary<string, string> LastQuery { get; private set; } = [];

    /// <summary>Adds the newest entry.</summary>
    public FakeHackingLogEntry Add(FakeHackingLogEntry entry)
    {
        entry.Id = Guid.NewGuid();
        Entries.Insert(0, entry);
        return entry;
    }

    public FakeHackingLogEntry Add(string targetName) => Add(new FakeHackingLogEntry(targetName));

    public Task AnnounceAsync() => _handlers?.OnEntriesAdded() ?? Task.CompletedTask;

    public Task ReconnectAsync() => _handlers?.OnReconnected() ?? Task.CompletedTask;

    public Task LoseConnectionAsync(bool stillRetrying) => _handlers?.OnConnectionLost(stillRetrying) ?? Task.CompletedTask;

    /// <remarks>Like the hub, it gives one notice as soon as the connection is open.</remarks>
    public async Task<IAsyncDisposable> ListenForHackingLogAsync(
        string apiBaseUrl, string href, HackingLogLiveHandlers handlers, CancellationToken cancellationToken = default)
    {
        if (ListenFailure is { } failure)
        {
            throw failure;
        }

        ListeningTo = href;
        _handlers = handlers;
        await handlers.OnEntriesAdded();
        return new Listening(this);
    }

    public async Task<SirenEntity> GetResourceAsync(string apiBaseUrl, string href, string locale,
        CancellationToken cancellationToken = default)
    {
        if (ReadFailure is { } failure)
        {
            throw failure;
        }

        var parts = href.Split('?');
        var query = parts.Length == 1
            ? []
            : parts[1].Split('&').Select(pair => pair.Split('=')).ToDictionary(pair => pair[0], pair => Uri.UnescapeDataString(pair[1]));
        switch (parts[0])
        {
            case LogHref:
                LastQuery = query;
                var page = Page(query);
                await LogDelay;
                return page;
            case "/api/v1/networks":
                return NetworkList(query.ContainsKey("includeDisabled"));
            case "/api/v1/characters":
                return CharacterList(query.GetValueOrDefault("search"), query.ContainsKey("includeArchived"));
            default:
                throw new ManagementApiException("errors.notFound", HttpStatusCode.NotFound);
        }
    }

    public Task<SirenEntity> SubmitActionAsync(string apiBaseUrl, SirenAction action, JsonElement? body, string locale,
        CancellationToken cancellationToken = default) =>
        Task.FromException<SirenEntity>(new NotSupportedException("The log is read-only."));

    public Task<byte[]> GetImageAsync(string apiBaseUrl, string href, string locale, CancellationToken cancellationToken = default) =>
        Task.FromException<byte[]>(new NotSupportedException("This fake serves no images."));

    public Task<byte[]> GetFileAsync(string apiBaseUrl, string href, string mediaType, string locale,
        CancellationToken cancellationToken = default) =>
        Task.FromException<byte[]>(new NotSupportedException("This fake serves no files."));

    public Task<byte[]> DownloadActionAsync(string apiBaseUrl, SirenAction action, JsonElement body, string mediaType,
        string locale, CancellationToken cancellationToken = default) =>
        Task.FromException<byte[]>(new NotSupportedException("This fake serves no files."));

    public Task<ManagementSession> SignInAsync(string apiBaseUrl, string userName, string password, string locale,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new ManagementSession(userName, "administrator", DateTimeOffset.UtcNow.AddHours(1)));

    public Task SignOutAsync(string apiBaseUrl, string locale, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task<ManagementSession> RenewSessionAsync(string apiBaseUrl, string locale, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ManagementSession("operator", "administrator", DateTimeOffset.UtcNow.AddHours(1)));

    public Task<ApiDiscovery> DiscoverAsync(string apiBaseUrl, string locale, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ApiDiscovery(
            new SirenEntity { Class = ["api"], Properties = Json(new { title = "Administration" }) },
            [new SirenLink { Rel = [SirenRelations.Navigation, SirenRelations.HackingLog], Href = LogHref, Title = "Hacking log" }]));

    private SirenEntity Page(Dictionary<string, string> query)
    {
        Guid? eventId = query.ContainsKey("allEvents") || !HasEvents ? null
            : query.TryGetValue("eventId", out var chosen) ? Guid.Parse(chosen) : CurrentEventId;
        var matching = Entries.Where(entry =>
                (eventId is null || entry.EventId == eventId)
                && Matches(query, "day", entry.Day.ToString("O", CultureInfo.InvariantCulture))
                && Matches(query, "characterId", entry.CharacterId?.ToString("D"))
                && (!query.ContainsKey("gameMasters") || entry.AdministratorName is not null)
                && Matches(query, "networkId", entry.NetworkId?.ToString("D"))
                && Matches(query, "kind", entry.Kind)
                && Matches(query, "datapadId", entry.DatapadId?.ToString("D"))
                && Matches(query, "breachId", entry.BreachId?.ToString("D"))
                && (!query.TryGetValue("search", out var search) || entry.TargetName.Contains(search, StringComparison.OrdinalIgnoreCase)))
            .ToArray();
        var page = query.TryGetValue("page", out var number) ? int.Parse(number, CultureInfo.InvariantCulture) : 1;
        var pageCount = Math.Max(1, (matching.Length + PageSize - 1) / PageSize);
        var shown = query.Where(pair => pair.Key is not ("page" or "eventId" or "allEvents")).ToDictionary();
        shown[eventId is null ? "allEvents" : "eventId"] = eventId?.ToString("D") ?? "true";
        List<SirenLink> links =
        [
            Link("self", PageHref(shown, page)),
            Link(SirenRelations.Characters, "/api/v1/characters"),
            Link(SirenRelations.Networks, "/api/v1/networks"),
            Link(SirenRelations.LiveUpdates, LiveHref)
        ];
        if (page > 1)
        {
            links.Add(Link(SirenRelations.Previous, PageHref(shown, page - 1)));
        }

        if (page < pageCount)
        {
            links.Add(Link(SirenRelations.Next, PageHref(shown, page + 1)));
        }

        return new SirenEntity
        {
            Class = ["hacking-log"],
            Properties = Json(new
            {
                title = "Hacking log",
                eventId,
                pageNumber = page,
                pageCount,
                totalCount = matching.Length,
                events = HasEvents
                    ? new[]
                    {
                        new { eventId = CurrentEventId, number = 2, name = "Winter", days = CurrentEventDays },
                        new { eventId = EarlierEventId, number = 1, name = "Spring", days = EarlierEventDays }
                    }
                    : []
            }),
            Entities = [.. matching.Skip((page - 1) * PageSize).Take(PageSize).Select(ToEntity)],
            Links = links,
            Actions =
            [
                new SirenAction
                {
                    Name = "filter-hacking-log",
                    Href = LogHref,
                    Method = "GET",
                    Fields =
                    [
                        .. FilterNames.Select(Field)
                    ]
                }
            ]
        };
    }

    private static bool Matches(Dictionary<string, string> query, string name, string? value) =>
        !query.TryGetValue(name, out var wanted) || wanted == value;

    private SirenSubEntity ToEntity(FakeHackingLogEntry entry) =>
        new()
        {
            Rel = ["item"],
            Class = ["hacking-log-entry"],
            Properties = Json(new
            {
                entryId = entry.Id,
                occurredAtUtc = new DateTimeOffset(entry.Day, new TimeOnly(12, 0), TimeSpan.Zero),
                kind = entry.Kind,
                character = Characters.Where(character => character.Id == entry.CharacterId)
                    .Select(character => new { characterId = character.Id, number = character.Number, name = character.Name })
                    .SingleOrDefault(),
                administratorName = entry.AdministratorName,
                target = entry.Target,
                targetName = entry.TargetName,
                networkName = entry.NetworkId is null ? null : entry.NetworkId == CivilianId ? "Civilian net" : MilitaryName,
                deviceId = entry.DeviceId,
                deviceName = entry.DeviceName,
                breachId = entry.BreachId,
                failure = entry.Failure,
                difficulty = entry.Difficulty,
                characterLevel = entry.CharacterLevel,
                plugName = entry.PlugName,
                oldLevel = entry.OldLevel,
                newLevel = entry.NewLevel
            })
        };

    private SirenEntity NetworkList(bool includeDisabled) =>
        new()
        {
            Class = ["network-collection"],
            Entities =
            [
                NetworkEntity(CivilianId, "CIV", "Civilian net", true),
                .. includeDisabled ? new[] { NetworkEntity(MilitaryId, "MIL", MilitaryName, false) } : []
            ],
            Links = [Link(SirenRelations.WithDisabled, "/api/v1/networks?includeDisabled=true")]
        };

    private static SirenSubEntity NetworkEntity(Guid id, string code, string name, bool isEnabled) =>
        new()
        {
            Rel = ["item"],
            Properties = Json(new { networkId = id, code, name, theme = "default", isEnabled, isDefault = false, version = 1 })
        };

    private SirenEntity CharacterList(string? search, bool includeArchived)
    {
        var found = Characters
            .Where(character => search is not null && character.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
                && (includeArchived || !character.IsArchived))
            .ToArray();
        return new SirenEntity
        {
            Class = ["character-collection"],
            Entities =
            [
                .. found.Take(CharacterPageSize)
                    .Select(character => new SirenSubEntity
                    {
                        Rel = ["item"],
                        Properties = Json(new
                        {
                            characterId = character.Id,
                            number = character.Number,
                            playerId = Guid.Empty,
                            playerDisplayName = "Ann",
                            name = character.Name,
                            experiencePoints = 0,
                            status = "active",
                            kind = "player",
                            hasDefaultNetwork = true,
                            networkIds = Array.Empty<Guid>(),
                            inboxes = Array.Empty<object>(),
                            qrIdentifier = "QR",
                            stats = Array.Empty<object>(),
                            isArchived = character.IsArchived,
                            version = 1
                        })
                    })
            ],
            Links = found.Length > CharacterPageSize ? [Link(SirenRelations.Next, "/api/v1/characters?page=2")] : [],
            Actions =
            [
                new SirenAction
                {
                    Name = "search-characters",
                    Href = "/api/v1/characters",
                    Method = "GET",
                    Fields = [Field("search"), Field("includeArchived")]
                }
            ]
        };
    }

    private static SirenLink Link(string relation, string href) => new() { Rel = [relation], Href = href };

    private static SirenField Field(string name) => new() { Name = name, Type = "text" };

    private static string PageHref(Dictionary<string, string> query, int page) =>
        $"{LogHref}?{string.Join('&', query.Append(new("page", page.ToString(CultureInfo.InvariantCulture)))
            .Select(pair => $"{pair.Key}={Uri.EscapeDataString(pair.Value)}"))}";

    private static JsonElement Json(object value) => JsonSerializer.SerializeToElement(value, JsonOptions);

    private sealed class Listening(FakeHackingLogApi api) : IAsyncDisposable
    {
        public ValueTask DisposeAsync()
        {
            api.ListeningTo = null;
            return ValueTask.CompletedTask;
        }
    }
}
