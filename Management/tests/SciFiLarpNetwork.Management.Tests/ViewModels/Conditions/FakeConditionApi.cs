using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Tests.ViewModels.Skills;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.Conditions;

/// <summary>
/// An in-memory condition catalog and character conditions that answer with the same Siren shape, links, actions and
/// error codes as the backend.
/// </summary>
internal sealed class FakeConditionApi : IManagementApiClient
{
    public const string ConditionsHref = "/api/v1/conditions";
    public const string CharactersHref = "/api/v1/characters";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public bool CanWrite { get; init; } = true;

    public int PageSize { get; init; } = 50;

    public List<FakeCondition> ConditionList { get; } = [];

    public List<FakeConditionCharacter> CharacterList { get; } = [];

    public List<Submission> Submissions { get; } = [];

    public List<string> Requests { get; } = [];

    /// <summary>One-shot failures for the next submission of the named action.</summary>
    public Dictionary<string, Exception> SubmitFailures { get; } = [];

    /// <summary>Runs before each submission, so a test can change the data as another user would.</summary>
    public Action<string>? BeforeSubmit { get; set; }

    public FakeCondition AddCondition(string name, string description = "Description", bool isArchived = false)
    {
        var condition = new FakeCondition(Guid.NewGuid(), name, description) { IsArchived = isArchived };
        ConditionList.Add(condition);
        return condition;
    }

    public FakeConditionCharacter AddCharacter(string name, bool isArchived = false)
    {
        var character = new FakeConditionCharacter(Guid.NewGuid(), CharacterList.Count + 1, name) { IsArchived = isArchived };
        CharacterList.Add(character);
        return character;
    }

    public static void Assign(FakeConditionCharacter character, FakeCondition condition, DateTimeOffset? at = null) =>
        character.Conditions.Add((condition.Id, at ?? new DateTimeOffset(2026, 12, 4, 10, 0, 0, TimeSpan.Zero)));

    public Task<SirenEntity> GetResourceAsync(string apiBaseUrl, string href, string locale, CancellationToken cancellationToken = default)
    {
        Requests.Add(href);
        var parts = href.Split('?');
        var query = (parts.Length > 1 ? parts[1] : string.Empty)
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split('='))
            .ToDictionary(pair => pair[0], pair => Uri.UnescapeDataString(pair[1]));
        var segments = parts[0].Split('/', StringSplitOptions.RemoveEmptyEntries);
        return Task.FromResult(segments switch
        {
            ["api", "v1", "conditions"] => Collection(query.ContainsKey("includeArchived")),
            ["api", "v1", "conditions", var id] => Entity(FindCondition(id)),
            ["api", "v1", "characters"] => CharacterPage(query),
            ["api", "v1", "characters", var id, "conditions"] => CharacterConditions(FindCharacter(id)),
            _ => throw new ManagementApiException("errors.notFound", HttpStatusCode.NotFound)
        });
    }

    public Task<SirenEntity> SubmitActionAsync(
        string apiBaseUrl,
        SirenAction action,
        JsonElement? body,
        string locale,
        CancellationToken cancellationToken = default)
    {
        Submissions.Add(new Submission(action.Name, body?.GetRawText()));
        BeforeSubmit?.Invoke(action.Name);
        if (SubmitFailures.Remove(action.Name, out var failure))
        {
            return Task.FromException<SirenEntity>(failure);
        }

        try
        {
            return Task.FromResult(Apply(action, body));
        }
        catch (ManagementApiException exception)
        {
            return Task.FromException<SirenEntity>(exception);
        }
    }

    public Task<byte[]> GetImageAsync(string apiBaseUrl, string href, string locale, CancellationToken cancellationToken = default) =>
        Task.FromException<byte[]>(new NotSupportedException("This fake serves no images."));

    public Task<byte[]> GetFileAsync(string apiBaseUrl, string href, string mediaType, string locale,
        CancellationToken cancellationToken = default) =>
        Task.FromException<byte[]>(new NotSupportedException("This fake serves no files."));

    public Task<byte[]> DownloadActionAsync(string apiBaseUrl, SirenAction action, JsonElement body, string mediaType,
        string locale, CancellationToken cancellationToken = default) =>
        Task.FromException<byte[]>(new NotSupportedException("This fake prints no files."));

    public Task<ManagementSession> SignInAsync(string apiBaseUrl, string userName, string password, string locale,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new ManagementSession(userName, "administrator", DateTimeOffset.UtcNow.AddHours(1)));

    public Task SignOutAsync(string apiBaseUrl, string locale, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task<ManagementSession> RenewSessionAsync(string apiBaseUrl, string locale, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ManagementSession("operator", "administrator", DateTimeOffset.UtcNow.AddHours(1)));

    public Task<ApiDiscovery> DiscoverAsync(string apiBaseUrl, string locale, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ApiDiscovery(
            new SirenEntity { Class = ["api"], Properties = Json(new { title = "Administration" }) },
            [new SirenLink { Rel = [SirenRelations.Navigation, SirenRelations.Conditions], Href = ConditionsHref, Title = "Conditions" }]));

    private SirenEntity Apply(SirenAction action, JsonElement? body)
    {
        var segments = action.Href.Split('/', StringSplitOptions.RemoveEmptyEntries);
        switch (action.Name)
        {
            case "create-condition":
                var created = new FakeCondition(Guid.NewGuid(), string.Empty, string.Empty);
                ApplyDetails(created, body!.Value);
                ConditionList.Add(created);
                return Entity(created);
            case "update-condition":
                var condition = FindCondition(segments[3]);
                RequireVersion(body!.Value, condition.Version);
                ApplyDetails(condition, body.Value);
                condition.Version++;
                return Entity(condition);
            case "archive-condition" or "unarchive-condition":
                var toggled = FindCondition(segments[3]);
                toggled.IsArchived = action.Name == "archive-condition";
                toggled.Version++;
                return Entity(toggled);
            case "assign-condition":
                var character = FindCharacter(segments[3]);
                RequireVersion(body!.Value, character.Version);
                var assigned = FindCondition(body.Value.GetProperty("conditionId").GetString()!);
                if (character.Conditions.Any(item => item.ConditionId == assigned.Id))
                {
                    throw new ManagementApiException("errors.conditionAlreadyAssigned", HttpStatusCode.Conflict);
                }

                if (assigned.IsArchived)
                {
                    throw new ManagementApiException("errors.conditionArchived", HttpStatusCode.BadRequest);
                }

                Assign(character, assigned, DateTimeOffset.UtcNow);
                character.Version++;
                return CharacterConditions(character);
            case "remove-condition":
                var holder = FindCharacter(segments[3]);
                RequireVersion(body!.Value, holder.Version);
                var conditionId = Guid.Parse(body.Value.GetProperty("conditionId").GetString()!);
                if (holder.Conditions.RemoveAll(item => item.ConditionId == conditionId) == 0)
                {
                    throw new ManagementApiException("errors.conditionNotAssigned", HttpStatusCode.Conflict);
                }

                holder.Version++;
                return CharacterConditions(holder);
            default:
                throw new ManagementApiException("errors.notFound", HttpStatusCode.NotFound);
        }
    }

    private void ApplyDetails(FakeCondition condition, JsonElement body)
    {
        var name = body.GetProperty("name").GetString()!.Trim();
        if (ConditionList.Any(other => other != condition && string.Equals(other.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new ManagementApiException("errors.nameAlreadyUsed", HttpStatusCode.Conflict);
        }

        string[] sampleCodes = [.. body.GetProperty("sampleCodes").EnumerateArray().Select(code => code.GetString()!)];
        if (ConditionList.FirstOrDefault(other => other != condition && other.SampleCodes.Intersect(sampleCodes).Any()) is { } holder)
        {
            throw new ManagementApiException("errors.sampleCodeAlreadyUsed", HttpStatusCode.Conflict,
                new Dictionary<string, IReadOnlyList<string>>
                {
                    ["sampleCode"] = [holder.SampleCodes.Intersect(sampleCodes).First()],
                    ["sampleCodeHolder"] = [holder.Name]
                });
        }

        condition.SampleCodes = sampleCodes;
        condition.Name = name;
        condition.Description = body.GetProperty("description").GetString()!.Trim();
    }

    private static void RequireVersion(JsonElement body, long version)
    {
        if (body.GetProperty("version").GetInt64() != version)
        {
            throw new ManagementApiException("errors.staleVersion", HttpStatusCode.Conflict);
        }
    }

    private FakeCondition FindCondition(string id) =>
        ConditionList.SingleOrDefault(condition => condition.Id == Guid.Parse(id))
        ?? throw new ManagementApiException("errors.notFound", HttpStatusCode.NotFound);

    private FakeConditionCharacter FindCharacter(string id) =>
        CharacterList.SingleOrDefault(character => character.Id == Guid.Parse(id))
        ?? throw new ManagementApiException("errors.notFound", HttpStatusCode.NotFound);

    private SirenEntity Collection(bool includeArchived) =>
        new()
        {
            Class = ["condition-collection"],
            Properties = Json(new { title = "Conditions", description = "Character conditions", includesArchived = includeArchived }),
            Entities = ConditionList
                .Where(condition => includeArchived || !condition.IsArchived)
                .OrderBy(condition => condition.Name, StringComparer.OrdinalIgnoreCase)
                .Select(condition => new SirenSubEntity { Rel = ["item"], Href = Href(condition), Properties = Properties(condition) })
                .ToArray(),
            Links =
            [
                new SirenLink { Rel = ["self"], Href = ConditionsHref },
                new SirenLink { Rel = [SirenRelations.WithArchived], Href = $"{ConditionsHref}?includeArchived=true" },
                new SirenLink { Rel = [SirenRelations.WithoutArchived], Href = ConditionsHref },
                new SirenLink { Rel = [SirenRelations.Characters], Href = CharactersHref }
            ],
            Actions = CanWrite ? [Action("create-condition", ConditionsHref, "POST")] : null
        };

    private SirenEntity Entity(FakeCondition condition) =>
        new()
        {
            Class = ["condition"],
            Properties = Properties(condition),
            Links = [new SirenLink { Rel = ["self"], Href = Href(condition) }],
            Actions = CanWrite
                ?
                [
                    Action("update-condition", Href(condition), "PUT"),
                    condition.IsArchived
                        ? Action("unarchive-condition", $"{Href(condition)}/unarchive", "POST")
                        : Action("archive-condition", $"{Href(condition)}/archive", "POST")
                ]
                : null
        };

    private SirenEntity CharacterPage(Dictionary<string, string> query)
    {
        var includeArchived = query.ContainsKey("includeArchived");
        var search = query.GetValueOrDefault("search");
        var pageNumber = int.Parse(query.GetValueOrDefault("page") ?? "1", System.Globalization.CultureInfo.InvariantCulture);
        var matches = CharacterList
            .Where(character => includeArchived || !character.IsArchived)
            .Where(character => search is null || character.Name.Contains(search, StringComparison.OrdinalIgnoreCase))
            .ToArray();
        var pageCount = Math.Max(1, (matches.Length + PageSize - 1) / PageSize);
        var links = new List<SirenLink> { new() { Rel = ["self"], Href = PageHref(pageNumber) } };
        if (pageNumber > 1)
        {
            links.Add(new SirenLink { Rel = [SirenRelations.Previous], Href = PageHref(pageNumber - 1) });
        }

        if (pageNumber < pageCount)
        {
            links.Add(new SirenLink { Rel = [SirenRelations.Next], Href = PageHref(pageNumber + 1) });
        }

        return new SirenEntity
        {
            Class = ["character-collection"],
            Properties = Json(new
            {
                title = "Characters",
                description = "Characters",
                search,
                includesArchived = includeArchived,
                pageNumber,
                pageCount,
                totalCount = matches.Length,
                playerTypes = Array.Empty<object>(),
                characterStatuses = Array.Empty<object>(),
                statTypes = Array.Empty<object>()
            }),
            Entities = matches
                .Skip((pageNumber - 1) * PageSize)
                .Take(PageSize)
                .Select(character => new SirenSubEntity
                {
                    Rel = ["item"],
                    Href = $"{CharactersHref}/{character.Id:D}",
                    Properties = CharacterProperties(character),
                    Links = [new SirenLink { Rel = [SirenRelations.CharacterConditions], Href = ConditionsOf(character) }]
                })
                .ToArray(),
            Links = links,
            Actions =
            [
                new SirenAction
                {
                    Name = "search-characters",
                    Href = CharactersHref,
                    Method = "GET",
                    Fields = [new SirenField { Name = "search" }, new SirenField { Name = "includeArchived" }]
                }
            ]
        };

        string PageHref(int page) =>
            $"{CharactersHref}?page={page}"
            + (search is null ? string.Empty : $"&search={Uri.EscapeDataString(search)}")
            + (includeArchived ? "&includeArchived=true" : string.Empty);
    }

    private SirenEntity CharacterConditions(FakeConditionCharacter character) =>
        new()
        {
            Class = ["character-conditions"],
            Properties = Json(new
            {
                characterId = character.Id,
                characterNumber = character.Number,
                characterName = character.Name,
                conditions = character.Conditions
                    .Select(item => (Condition: ConditionList.Single(condition => condition.Id == item.ConditionId), item.AssignedAtUtc))
                    .OrderBy(item => item.Condition.Name, StringComparer.OrdinalIgnoreCase)
                    .Select(item => new
                    {
                        conditionId = item.Condition.Id,
                        name = item.Condition.Name,
                        description = item.Condition.Description,
                        isArchived = item.Condition.IsArchived,
                        assignedAtUtc = item.AssignedAtUtc
                    })
                    .ToArray(),
                version = character.Version
            }),
            Links =
            [
                new SirenLink { Rel = ["self"], Href = ConditionsOf(character) },
                new SirenLink { Rel = [SirenRelations.Conditions], Href = ConditionsHref }
            ],
            Actions = CanWrite
                ?
                [
                    Action("assign-condition", ConditionsOf(character), "POST"),
                    Action("remove-condition", $"{ConditionsOf(character)}/remove", "POST")
                ]
                : null
        };

    private static string ConditionsOf(FakeConditionCharacter character) => $"{CharactersHref}/{character.Id:D}/conditions";

    private static SirenAction Action(string name, string href, string method) =>
        new() { Name = name, Href = href, Method = method, Type = "application/json" };

    private static string Href(FakeCondition condition) => $"{ConditionsHref}/{condition.Id:D}";

    private static JsonElement Properties(FakeCondition condition) =>
        Json(new
        {
            conditionId = condition.Id,
            name = condition.Name,
            description = condition.Description,
            sampleCodes = condition.SampleCodes,
            isArchived = condition.IsArchived,
            version = condition.Version
        });

    private static JsonElement CharacterProperties(FakeConditionCharacter character) =>
        Json(new
        {
            characterId = character.Id,
            number = character.Number,
            playerId = Guid.Empty,
            playerDisplayName = "Ann",
            name = character.Name,
            experiencePoints = 0,
            status = "alive",
            qrIdentifier = "qr",
            stats = Array.Empty<object>(),
            isArchived = character.IsArchived,
            version = character.Version
        });

    private static JsonElement Json(object value) => JsonSerializer.SerializeToElement(value, JsonOptions);
}

internal sealed class FakeCondition(Guid id, string name, string description)
{
    public Guid Id { get; } = id;

    public string Name { get; set; } = name;

    public string Description { get; set; } = description;

    public IReadOnlyList<string> SampleCodes { get; set; } = [];

    public bool IsArchived { get; set; }

    public long Version { get; set; } = 1;
}

internal sealed class FakeConditionCharacter(Guid id, int number, string name)
{
    public Guid Id { get; } = id;

    public int Number { get; } = number;

    public string Name { get; } = name;

    public bool IsArchived { get; init; }

    public List<(Guid ConditionId, DateTimeOffset AssignedAtUtc)> Conditions { get; } = [];

    public long Version { get; set; } = 1;
}
