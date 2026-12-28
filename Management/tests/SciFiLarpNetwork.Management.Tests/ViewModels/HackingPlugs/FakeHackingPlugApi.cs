using System.Globalization;
using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Api.HackingPlugs;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.HackingPlugs;

/// <summary>In-memory hacking plugs that answer with the same Siren shape, links, actions and error codes as the backend.</summary>
internal sealed class FakeHackingPlugApi : IManagementApiClient
{
    public const string PlugsHref = "/api/v1/hacking-plugs";
    public const string LiveHref = "/api/v1/hacking-plugs/live";
    public static readonly byte[] CardsPdf = "%PDF-cards"u8.ToArray();
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private HackingPlugLiveHandlers? _handlers;

    public bool CanWrite { get; init; } = true;

    public Exception? ListenFailure { get; init; }

    /// <summary>Runs while the live connection opens, so a test can change the data as another user would.</summary>
    public Action? WhileConnecting { get; set; }

    public string? ListeningTo { get; private set; }

    public int PageSize { get; init; } = 50;

    public List<FakeHackingPlug> Plugs { get; } = [];

    public List<(string Action, JsonElement? Body)> Submissions { get; } = [];

    /// <summary>One-shot failures, thrown instead of doing the named action.</summary>
    public Dictionary<string, Exception> SubmitFailures { get; } = [];

    /// <summary>One-shot failures, thrown after the named action was done, as when its answer is lost.</summary>
    public Dictionary<string, Exception> LostAnswers { get; } = [];

    /// <summary>Delays every submission until the task ends.</summary>
    public Task SubmitDelay { get; set; } = Task.CompletedTask;

    /// <summary>Runs before each submission, so a test can change the data as another user would.</summary>
    public Action<string>? BeforeSubmit { get; set; }

    /// <summary>Delays the list without the archived plugs until the task ends.</summary>
    public Task ListDelay { get; set; } = Task.CompletedTask;

    /// <summary>Delays the list with the archived plugs until the task ends.</summary>
    public Task ArchivedDelay { get; set; } = Task.CompletedTask;

    /// <summary>Delays the history of a plug until the task ends.</summary>
    public Dictionary<Guid, Task> UsesDelays { get; } = [];

    /// <summary>Thrown by every read, when set.</summary>
    public Exception? ReadFailure { get; set; }

    public FakeHackingPlug Add(string name)
    {
        var plug = new FakeHackingPlug(Guid.NewGuid(), name);
        Plugs.Add(plug);
        return plug;
    }

    public Task AnnounceAsync() => _handlers?.OnPlugsChanged() ?? Task.CompletedTask;

    public Task ReconnectAsync() => _handlers?.OnReconnected() ?? Task.CompletedTask;

    public Task LoseConnectionAsync(bool stillRetrying) => _handlers?.OnConnectionLost(stillRetrying) ?? Task.CompletedTask;

    /// <remarks>Like the hub, it gives one notice as soon as the connection is open.</remarks>
    public async Task<IAsyncDisposable> ListenForHackingPlugsAsync(
        string apiBaseUrl, string href, HackingPlugLiveHandlers handlers, CancellationToken cancellationToken = default)
    {
        if (ListenFailure is { } failure)
        {
            throw failure;
        }

        WhileConnecting?.Invoke();
        ListeningTo = href;
        _handlers = handlers;
        await handlers.OnPlugsChanged();
        return new Listening(this);
    }

    public JsonElement Sent(string action) => Submissions.Last(submission => submission.Action == action).Body!.Value;

    public async Task<SirenEntity> GetResourceAsync(string apiBaseUrl, string href, string locale,
        CancellationToken cancellationToken = default)
    {
        if (ReadFailure is { } failure)
        {
            throw failure;
        }

        var parts = href.Split('?');
        switch (parts[0].Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            case ["api", "v1", "hacking-plugs"]:
                var includeArchived = parts.Length > 1;
                await (includeArchived ? ArchivedDelay : ListDelay);
                return Collection(includeArchived);
            case ["api", "v1", "hacking-plugs", var id]:
                return Entity(Find(id));
            case ["api", "v1", "hacking-plugs", var id, "uses"]:
                var plug = Find(id);
                await UsesDelays.GetValueOrDefault(plug.Id, Task.CompletedTask);
                return UsesPage(plug, parts.Length > 1 ? int.Parse(parts[1]["page=".Length..], CultureInfo.InvariantCulture) : 1);
            default:
                throw NotFound();
        }
    }

    public async Task<SirenEntity> SubmitActionAsync(string apiBaseUrl, SirenAction action, JsonElement? body, string locale,
        CancellationToken cancellationToken = default)
    {
        Submissions.Add((action.Name, body));
        await SubmitDelay;
        BeforeSubmit?.Invoke(action.Name);
        if (SubmitFailures.Remove(action.Name, out var failure))
        {
            throw failure;
        }

        var answer = Apply(action, body);
        return LostAnswers.Remove(action.Name, out var lost) ? throw lost : answer;
    }

    public Task<byte[]> GetImageAsync(string apiBaseUrl, string href, string locale, CancellationToken cancellationToken = default) =>
        Task.FromException<byte[]>(new NotSupportedException("This fake serves no images."));

    public Task<byte[]> GetFileAsync(string apiBaseUrl, string href, string mediaType, string locale,
        CancellationToken cancellationToken = default) =>
        Task.FromException<byte[]>(new NotSupportedException("This fake serves no files."));

    public async Task<byte[]> DownloadActionAsync(string apiBaseUrl, SirenAction action, JsonElement body, string mediaType,
        string locale, CancellationToken cancellationToken = default)
    {
        Submissions.Add((action.Name, body));
        await SubmitDelay;
        return SubmitFailures.Remove(action.Name, out var failure) ? throw failure : CardsPdf;
    }

    public Task<ManagementSession> SignInAsync(string apiBaseUrl, string userName, string password, string locale,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new ManagementSession(userName, "administrator", DateTimeOffset.UtcNow.AddHours(1)));

    public Task SignOutAsync(string apiBaseUrl, string locale, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task<ManagementSession> RenewSessionAsync(string apiBaseUrl, string locale, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ManagementSession("operator", "administrator", DateTimeOffset.UtcNow.AddHours(1)));

    public Task<ApiDiscovery> DiscoverAsync(string apiBaseUrl, string locale, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ApiDiscovery(
            new SirenEntity { Class = ["api"], Properties = Json(new { title = "Administration" }) },
            [new SirenLink { Rel = [SirenRelations.Navigation, SirenRelations.HackingPlugs], Href = PlugsHref, Title = "Hacking plugs" }]));

    private SirenEntity Apply(SirenAction action, JsonElement? body)
    {
        if (action.Name == "create-hacking-plug")
        {
            var plugId = body!.Value.GetProperty("plugId").GetGuid();
            if (Plugs.SingleOrDefault(plug => plug.Id == plugId) is { } existing)
            {
                return Entity(existing);
            }

            var created = new FakeHackingPlug(plugId, string.Empty);
            ApplyValues(created, body.Value);
            Plugs.Add(created);
            return Entity(created);
        }

        var changed = Find(action.Href.Split('/')[4]);
        if (body is { } versioned && versioned.GetProperty("version").GetInt64() != changed.Version)
        {
            throw new ManagementApiException("errors.staleVersion", HttpStatusCode.Conflict);
        }

        changed.Version++;
        switch (action.Name)
        {
            case "update-hacking-plug":
                ApplyValues(changed, body!.Value);
                return Entity(changed);
            default:
                changed.IsArchived = action.Name == "archive-hacking-plug";
                return Entity(changed);
        }
    }

    private static void ApplyValues(FakeHackingPlug plug, JsonElement body)
    {
        plug.Name = body.GetProperty("name").GetString()!;
        plug.Kind = body.GetProperty("kind").GetString()!;
        plug.Level = body.GetProperty("level").Deserialize<int?>();
        plug.BoostLevels = body.GetProperty("boostLevels").Deserialize<decimal?>();
        plug.CeilingDifficulty = body.GetProperty("ceilingDifficulty").Deserialize<int?>();
        plug.UsageMode = body.GetProperty("usageMode").GetString()!;
        plug.RemainingUses = body.GetProperty("remainingUses").Deserialize<int?>();
    }

    private FakeHackingPlug Find(string id) => Plugs.SingleOrDefault(plug => plug.Id == Guid.Parse(id)) ?? throw NotFound();

    private static ManagementApiException NotFound() => new("errors.notFound", HttpStatusCode.NotFound);

    private SirenEntity Collection(bool includeArchived) =>
        new()
        {
            Class = ["hacking-plug-collection"],
            Properties = Json(new { title = "Hacking plugs", description = "Plugs", includesArchived = includeArchived }),
            Entities =
            [
                .. Plugs.Where(plug => includeArchived || !plug.IsArchived).OrderBy(plug => plug.Name, StringComparer.Ordinal)
                    .Select(plug => new SirenSubEntity
                    {
                        Rel = ["item"],
                        Href = Href(plug),
                        Properties = Properties(plug),
                        Links = [new SirenLink { Rel = [SirenRelations.HackingPlugUses], Href = $"{Href(plug)}/uses" }],
                        Actions = Actions(plug)
                    })
            ],
            Links =
            [
                new SirenLink { Rel = ["self"], Href = PlugsHref },
                new SirenLink { Rel = [SirenRelations.WithArchived], Href = $"{PlugsHref}?includeArchived=true" },
                new SirenLink { Rel = [SirenRelations.LiveUpdates], Href = LiveHref }
            ],
            Actions =
            [
                Action("preview-hacking-plug-cards", $"{PlugsHref}/cards/preview", "POST"),
                .. CanWrite
                    ? new[]
                    {
                        Action("create-hacking-plug", PlugsHref, "POST"),
                        Action("print-hacking-plug-cards", $"{PlugsHref}/cards", "POST")
                    }
                    : []
            ]
        };

    private SirenEntity Entity(FakeHackingPlug plug) =>
        new() { Class = ["hacking-plug"], Properties = Properties(plug), Actions = Actions(plug) };

    private SirenEntity UsesPage(FakeHackingPlug plug, int page)
    {
        var pageCount = Math.Max(1, (plug.Uses.Count + PageSize - 1) / PageSize);
        var links = new List<SirenLink> { new() { Rel = ["self"], Href = $"{Href(plug)}/uses?page={page}" } };
        if (page > 1)
        {
            links.Add(new SirenLink { Rel = [SirenRelations.Previous], Href = $"{Href(plug)}/uses?page={page - 1}" });
        }

        if (page < pageCount)
        {
            links.Add(new SirenLink { Rel = [SirenRelations.Next], Href = $"{Href(plug)}/uses?page={page + 1}" });
        }

        return new SirenEntity
        {
            Class = ["hacking-plug-uses"],
            Properties = Json(new { title = "Use history", pageNumber = page, pageCount, totalCount = plug.Uses.Count }),
            Entities =
            [
                .. plug.Uses.Skip((page - 1) * PageSize).Take(PageSize).Select(use => new SirenSubEntity
                {
                    Rel = ["item"],
                    Properties = Json(new
                    {
                        usedAtUtc = new DateTimeOffset(2026, 12, 4, 10, 0, 0, TimeSpan.Zero),
                        characterId = Guid.Empty,
                        characterName = use.Character,
                        target = use.Target,
                        challengeId = Guid.Empty,
                        kind = plug.Kind
                    })
                })
            ],
            Links = links
        };
    }

    private SirenAction[]? Actions(FakeHackingPlug plug) => !CanWrite
        ? null
        :
        [
            Action("update-hacking-plug", Href(plug), "PUT"),
            plug.IsArchived
                ? Action("unarchive-hacking-plug", $"{Href(plug)}/unarchive", "POST")
                : Action("archive-hacking-plug", $"{Href(plug)}/archive", "POST")
        ];

    private static SirenAction Action(string name, string href, string method) =>
        new() { Name = name, Href = href, Method = method, Type = "application/json" };

    private static string Href(FakeHackingPlug plug) => $"{PlugsHref}/{plug.Id:D}";

    private static JsonElement Properties(FakeHackingPlug plug) =>
        Json(new
        {
            plugId = plug.Id,
            name = plug.Name,
            kind = plug.Kind,
            level = plug.Level,
            boostLevels = plug.BoostLevels,
            ceilingDifficulty = plug.CeilingDifficulty,
            usageMode = plug.UsageMode,
            remainingUses = plug.RemainingUses,
            isArchived = plug.IsArchived,
            hasCode = plug.HasCode,
            version = plug.Version
        });

    private static JsonElement Json(object value) => JsonSerializer.SerializeToElement(value, JsonOptions);

    private sealed class Listening(FakeHackingPlugApi api) : IAsyncDisposable
    {
        public ValueTask DisposeAsync()
        {
            api.ListeningTo = null;
            return ValueTask.CompletedTask;
        }
    }
}
