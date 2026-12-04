using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.EventPrints;

/// <summary>
/// In-memory events, catalogs and print lists that answer with the same Siren shape, links, actions and error codes as
/// the backend. A printed part's PDF holds the text <c>group/part/runId</c>, so tests can see what was asked for. A part
/// whose group fingerprint no longer matches the list is refused, as on the server.
/// </summary>
internal sealed class FakeEventPrintApi : IManagementApiClient
{
    public const string EventsHref = "/api/v1/events";
    public const string ItemsHref = "/api/v1/items";
    public const string ItemTypesHref = "/api/v1/item-types";
    public const string SubstancesHref = "/api/v1/substances";
    public const string SubstanceTypesHref = "/api/v1/substance-types";
    public const string DatapadsHref = "/api/v1/datapads";
    private const int MaxCardsPerPart = 200;
    private const int CatalogPageSize = 50;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly string[] Groups = ["items", "ingredients", "substances", "datapads"];

    public bool CanWrite { get; init; } = true;

    public int PageSize { get; init; } = 50;

    public List<FakePrintEvent> EventList { get; } = [];

    public List<FakeSubject> Subjects { get; } = [];

    public List<(Guid Id, string Kind, string Name, bool IsArchived)> Types { get; } = [];

    public List<(string Name, string? Body)> Submissions { get; } = [];

    /// <summary>Each print or preview request: the action name and its body.</summary>
    public List<(string Name, string Body)> Downloads { get; } = [];

    public List<string> Requests { get; } = [];

    /// <summary>Failures for print requests of the named group; each failure is used once.</summary>
    public Dictionary<string, Queue<Exception>> PrintFailures { get; } = [];

    /// <summary>When set, every catalog and type request fails with it.</summary>
    public Exception? CatalogFailure { get; set; }

    /// <summary>One-shot failures for the next submission of the named action.</summary>
    public Dictionary<string, Exception> SubmitFailures { get; } = [];

    public FakePrintEvent AddEvent(string name, string status = "open", bool isArchived = false)
    {
        var larpEvent = new FakePrintEvent(Guid.NewGuid(), EventList.Count + 1, name) { Status = status, IsArchived = isArchived };
        EventList.Add(larpEvent);
        return larpEvent;
    }

    public Guid AddType(string kind, string name, bool isArchived = false)
    {
        var id = Guid.NewGuid();
        Types.Add((id, kind, name, isArchived));
        return id;
    }

    /// <param name="role">For substances: <c>ingredient</c>, or another role such as <c>medicine</c>.</param>
    public FakeSubject AddSubject(string kind, string name, Guid? typeId = null, string role = "medicine", bool isArchived = false)
    {
        var subject = new FakeSubject(kind, Guid.NewGuid(), name, typeId ?? Guid.Empty, role) { IsArchived = isArchived };
        Subjects.Add(subject);
        return subject;
    }

    public static void Put(FakePrintEvent larpEvent, FakeSubject subject, int copies) =>
        larpEvent.Entries[(subject.Kind, subject.Id)] = copies;

    public Task<SirenEntity> GetResourceAsync(string apiBaseUrl, string href, string locale, CancellationToken cancellationToken = default)
    {
        Requests.Add(href);
        var parts = href.Split('?');
        var query = (parts.Length > 1 ? parts[1] : string.Empty)
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split('='))
            .ToDictionary(pair => pair[0], pair => Uri.UnescapeDataString(pair[1]));
        var segments = parts[0].Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (CatalogFailure is not null && segments is ["api", "v1", not "events", ..])
        {
            return Task.FromException<SirenEntity>(CatalogFailure);
        }

        try
        {
            return Task.FromResult(segments switch
            {
                ["api", "v1", "events"] => EventPage(query),
                ["api", "v1", "events", var id, "print-list"] => PrintList(FindEvent(id)),
                ["api", "v1", "items"] => Catalog("item", ItemsHref, "search-items", "itemTypeId", ItemTypesHref, query),
                ["api", "v1", "substances"] => Catalog("substance", SubstancesHref, "search-substances", "substanceTypeId", SubstanceTypesHref, query),
                ["api", "v1", "datapads"] => Catalog("datapad", DatapadsHref, "search-datapads", null, null, query),
                ["api", "v1", "item-types"] => TypeCollection("item", ItemTypesHref, query.ContainsKey("includeArchived")),
                ["api", "v1", "substance-types"] => TypeCollection("substance", SubstanceTypesHref, query.ContainsKey("includeArchived")),
                _ => throw new ManagementApiException("errors.notFound", HttpStatusCode.NotFound)
            });
        }
        catch (ManagementApiException exception)
        {
            return Task.FromException<SirenEntity>(exception);
        }
    }

    public Task<SirenEntity> SubmitActionAsync(string apiBaseUrl, SirenAction action, JsonElement? body, string locale,
        CancellationToken cancellationToken = default)
    {
        Submissions.Add((action.Name, body?.GetRawText()));
        if (SubmitFailures.Remove(action.Name, out var failure))
        {
            return Task.FromException<SirenEntity>(failure);
        }

        try
        {
            var larpEvent = FindEvent(action.Href.Split('/', StringSplitOptions.RemoveEmptyEntries)[3]);
            if (larpEvent.Status != "open")
            {
                throw new ManagementApiException("errors.printListEventClosed", HttpStatusCode.Conflict);
            }

            var key = (body!.Value.GetProperty("kind").GetString()!, body.Value.GetProperty("subjectId").GetGuid());
            switch (action.Name)
            {
                case "set-print-entry":
                    var copies = body.Value.GetProperty("copies").GetInt32();
                    if (copies is < 1 or > 50)
                    {
                        throw new ManagementApiException("errors.invalidPrintListCopyCount", HttpStatusCode.BadRequest);
                    }

                    if (Subjects.Single(subject => (subject.Kind, subject.Id) == key).IsArchived)
                    {
                        throw new ManagementApiException("errors.printSubjectArchived", HttpStatusCode.Conflict);
                    }

                    larpEvent.Entries[key] = copies;
                    break;
                case "remove-print-entry":
                    if (!larpEvent.Entries.Remove(key))
                    {
                        throw new ManagementApiException("errors.notOnPrintList", HttpStatusCode.Conflict);
                    }

                    break;
                default:
                    throw new ManagementApiException("errors.notFound", HttpStatusCode.NotFound);
            }

            return Task.FromResult(PrintList(larpEvent));
        }
        catch (ManagementApiException exception)
        {
            return Task.FromException<SirenEntity>(exception);
        }
    }

    public Task<byte[]> DownloadActionAsync(string apiBaseUrl, SirenAction action, JsonElement body, string mediaType,
        string locale, CancellationToken cancellationToken = default)
    {
        Downloads.Add((action.Name, body.GetRawText()));
        var group = body.GetProperty("group").GetString()!;
        var larpEvent = EventList.Single(candidate => action.Href.Contains(candidate.Id.ToString("D"), StringComparison.Ordinal));
        if (body.GetProperty("fingerprint").GetString() != Fingerprint(larpEvent, group))
        {
            return Task.FromException<byte[]>(new ManagementApiException("errors.unknownPrintPart", HttpStatusCode.BadRequest));
        }

        if (action.Name == "print-event-print" && PrintFailures.TryGetValue(group, out var failures) && failures.Count > 0)
        {
            return Task.FromException<byte[]>(failures.Dequeue());
        }

        var runId = body.TryGetProperty("runId", out var run) ? run.GetGuid().ToString("D") : "preview";
        return Task.FromResult(Encoding.UTF8.GetBytes(
            string.Create(CultureInfo.InvariantCulture, $"{group}/{body.GetProperty("part").GetInt32()}/{runId}")));
    }

    public Task<byte[]> GetImageAsync(string apiBaseUrl, string href, string locale, CancellationToken cancellationToken = default) =>
        Task.FromException<byte[]>(new NotSupportedException("This fake serves no images."));

    public Task<byte[]> GetFileAsync(string apiBaseUrl, string href, string mediaType, string locale,
        CancellationToken cancellationToken = default) =>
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
            [
                new SirenLink { Rel = [SirenRelations.Navigation, SirenRelations.Events], Href = EventsHref, Title = "Events" },
                new SirenLink { Rel = [SirenRelations.Navigation, SirenRelations.EventPrints], Href = EventsHref, Title = "Event printing" }
            ]));

    private FakePrintEvent FindEvent(string id) =>
        EventList.SingleOrDefault(larpEvent => larpEvent.Id == Guid.Parse(id))
        ?? throw new ManagementApiException("errors.notFound", HttpStatusCode.NotFound);

    private SirenEntity EventPage(Dictionary<string, string> query)
    {
        var pageNumber = int.Parse(query.GetValueOrDefault("page") ?? "1", CultureInfo.InvariantCulture);
        var visible = EventList.Where(larpEvent => !larpEvent.IsArchived).ToArray();
        var pageCount = Math.Max(1, (visible.Length + PageSize - 1) / PageSize);
        var links = new List<SirenLink> { new() { Rel = ["self"], Href = $"{EventsHref}?page={pageNumber}" } };
        if (pageNumber > 1)
        {
            links.Add(new SirenLink { Rel = [SirenRelations.Previous], Href = $"{EventsHref}?page={pageNumber - 1}" });
        }

        if (pageNumber < pageCount)
        {
            links.Add(new SirenLink { Rel = [SirenRelations.Next], Href = $"{EventsHref}?page={pageNumber + 1}" });
        }

        return new SirenEntity
        {
            Class = ["event-collection"],
            Properties = Json(new
            {
                title = "Events",
                description = "Events",
                includesArchived = false,
                pageNumber,
                pageCount,
                totalCount = visible.Length,
                statuses = new[] { new { name = "open", title = "Open" }, new { name = "closed", title = "Closed" } }
            }),
            Entities = visible
                .Skip((pageNumber - 1) * PageSize)
                .Take(PageSize)
                .Select(larpEvent => new SirenSubEntity
                {
                    Rel = ["item"],
                    Href = $"{EventsHref}/{larpEvent.Id:D}",
                    Properties = Json(new
                    {
                        eventId = larpEvent.Id,
                        number = larpEvent.Number,
                        name = larpEvent.Name,
                        status = larpEvent.Status,
                        isArchived = larpEvent.IsArchived,
                        firstDate = "2026-12-05",
                        lastDate = "2026-12-06",
                        days = Array.Empty<object>(),
                        participantCount = 0,
                        version = 1
                    }),
                    Links = [new SirenLink { Rel = [SirenRelations.EventPrintList], Href = PrintListHref(larpEvent) }]
                })
                .ToArray(),
            Links = links
        };
    }

    private static string PrintListHref(FakePrintEvent larpEvent) => $"{EventsHref}/{larpEvent.Id:D}/print-list";

    private SirenEntity PrintList(FakePrintEvent larpEvent)
    {
        var path = PrintListHref(larpEvent);
        var actions = new List<SirenAction> { Action("preview-event-print", $"{path}/preview") };
        if (CanWrite)
        {
            actions.Add(Action("print-event-print", $"{path}/print"));
            if (larpEvent.Status == "open")
            {
                actions.Add(Action("set-print-entry", path));
                actions.Add(Action("remove-print-entry", $"{path}/remove"));
            }
        }

        return new SirenEntity
        {
            Class = ["event-print-list"],
            Properties = Json(new
            {
                eventId = larpEvent.Id,
                eventNumber = larpEvent.Number,
                eventName = larpEvent.Name,
                eventStatus = larpEvent.Status,
                groups = Groups.Select(group => GroupOf(larpEvent, group)).ToArray()
            }),
            Links =
            [
                new SirenLink { Rel = ["self"], Href = path },
                new SirenLink { Rel = [SirenRelations.Items], Href = ItemsHref },
                new SirenLink { Rel = [SirenRelations.Substances], Href = SubstancesHref },
                new SirenLink { Rel = [SirenRelations.Datapads], Href = DatapadsHref }
            ],
            Actions = actions
        };
    }

    private string Fingerprint(FakePrintEvent larpEvent, string group) =>
        string.Join(';', Printable(larpEvent, group).Select(entry => $"{entry.Subject.Id:N}:{entry.Copies}"));

    private (FakeSubject Subject, int Copies)[] Printable(FakePrintEvent larpEvent, string group) =>
        [.. Entries(larpEvent, group).Where(entry => !entry.Subject.IsArchived)];

    private (FakeSubject Subject, int Copies)[] Entries(FakePrintEvent larpEvent, string group) =>
        [
            .. larpEvent.Entries
                .Select(pair => (Subject: Subjects.Single(subject => (subject.Kind, subject.Id) == pair.Key), Copies: pair.Value))
                .Where(entry => GroupName(entry.Subject) == group)
                .OrderBy(entry => entry.Subject.Name, StringComparer.Ordinal)
        ];

    private object GroupOf(FakePrintEvent larpEvent, string group)
    {
        var entries = Entries(larpEvent, group);
        var cards = Printable(larpEvent, group).Sum(entry => entry.Copies);
        return new
        {
            group,
            entries = entries.Select(entry => new
            {
                kind = entry.Subject.Kind,
                subjectId = entry.Subject.Id,
                name = entry.Subject.Name,
                detail = Detail(entry.Subject),
                copies = entry.Copies,
                isArchived = entry.Subject.IsArchived
            }).ToArray(),
            cardCount = cards,
            partCount = (cards + MaxCardsPerPart - 1) / MaxCardsPerPart,
            fingerprint = Fingerprint(larpEvent, group)
        };
    }

    private static string GroupName(FakeSubject subject) =>
        subject.Kind switch
        {
            "item" => "items",
            "datapad" => "datapads",
            _ => subject.Role == "ingredient" ? "ingredients" : "substances"
        };

    private string Detail(FakeSubject subject) =>
        subject.Kind == "datapad" ? "AAA111" : Types.SingleOrDefault(type => type.Id == subject.TypeId).Name ?? string.Empty;

    private SirenEntity Catalog(string kind, string href, string searchName, string? typeField, string? typesHref,
        Dictionary<string, string> query)
    {
        var search = query.GetValueOrDefault("search");
        var typeId = typeField is not null && query.TryGetValue(typeField, out var value) ? Guid.Parse(value) : (Guid?)null;
        var found = Subjects
            .Where(subject => subject.Kind == kind && !subject.IsArchived)
            .Where(subject => search is null || subject.Name.Contains(search, StringComparison.OrdinalIgnoreCase))
            .Where(subject => typeId is null || subject.TypeId == typeId)
            .OrderBy(subject => subject.Name, StringComparer.Ordinal)
            .ToList();
        var links = new List<SirenLink> { new() { Rel = ["self"], Href = href } };
        if (found.Count > CatalogPageSize)
        {
            links.Add(new SirenLink { Rel = [SirenRelations.Next], Href = $"{href}?page=2" });
        }

        if (typesHref is not null)
        {
            links.Add(new SirenLink { Rel = [kind == "item" ? SirenRelations.ItemTypes : SirenRelations.SubstanceTypes], Href = typesHref });
        }

        return new SirenEntity
        {
            Class = [$"{kind}-collection"],
            Properties = Json(new { title = kind }),
            Entities = found
                .Take(CatalogPageSize)
                .Select(subject => new SirenSubEntity { Rel = ["item"], Properties = SubjectProperties(subject) })
                .ToArray(),
            Links = links,
            Actions =
            [
                new SirenAction
                {
                    Name = searchName,
                    Href = href,
                    Method = "GET",
                    Fields =
                    [
                        new SirenField { Name = "search" },
                        new SirenField { Name = "includeArchived" },
                        .. typeField is null ? Array.Empty<SirenField>() : [new SirenField { Name = typeField }]
                    ]
                }
            ]
        };
    }

    private static JsonElement SubjectProperties(FakeSubject subject) =>
        subject.Kind switch
        {
            "item" => Json(new
            {
                itemId = subject.Id,
                name = subject.Name,
                itemTypeId = subject.TypeId,
                rarityId = Guid.Empty,
                cost = 0,
                components = Array.Empty<object>(),
                isArchived = subject.IsArchived,
                version = 1
            }),
            "substance" => Json(new
            {
                substanceId = subject.Id,
                name = subject.Name,
                substanceTypeId = subject.TypeId,
                role = subject.Role,
                rarityId = Guid.Empty,
                cost = 0,
                useMode = "contact",
                efficacy = 1,
                ingredients = Array.Empty<object>(),
                isArchived = subject.IsArchived,
                version = 1
            }),
            _ => Json(new
            {
                datapadId = subject.Id,
                name = subject.Name,
                accessCode = "AAA111",
                hackingDifficulty = 0,
                isArchived = subject.IsArchived
            })
        };

    private SirenEntity TypeCollection(string kind, string href, bool includeArchived) =>
        new()
        {
            Class = ["type-collection"],
            Properties = Json(new { title = "Types" }),
            Entities = Types
                .Where(type => type.Kind == kind && (includeArchived || !type.IsArchived))
                .Select(type => new SirenSubEntity
                {
                    Rel = ["item"],
                    Properties = kind == "item"
                        ? Json(new { itemTypeId = type.Id, name = type.Name, position = 0, isArchived = type.IsArchived, version = 1 })
                        : Json(new { substanceTypeId = type.Id, name = type.Name, role = "medicine", isArchived = type.IsArchived, version = 1 })
                })
                .ToArray(),
            Links =
            [
                new SirenLink { Rel = ["self"], Href = href },
                new SirenLink { Rel = [SirenRelations.WithArchived], Href = $"{href}?includeArchived=true" }
            ]
        };

    private static SirenAction Action(string name, string href) =>
        new() { Name = name, Href = href, Method = "POST", Type = "application/json" };

    private static JsonElement Json(object value) => JsonSerializer.SerializeToElement(value, JsonOptions);
}

internal sealed class FakePrintEvent(Guid id, int number, string name)
{
    public Guid Id { get; } = id;

    public int Number { get; } = number;

    public string Name { get; } = name;

    public string Status { get; set; } = "open";

    public bool IsArchived { get; set; }

    public Dictionary<(string Kind, Guid SubjectId), int> Entries { get; } = [];
}

internal sealed class FakeSubject(string kind, Guid id, string name, Guid typeId, string role)
{
    public string Kind { get; } = kind;

    public Guid Id { get; } = id;

    public string Name { get; } = name;

    public Guid TypeId { get; } = typeId;

    public string Role { get; } = role;

    public bool IsArchived { get; set; }
}
