using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.Skills;

/// <summary>
/// An in-memory talent and skill catalog that answers with the same Siren shape, links and actions as the backend.
/// </summary>
internal sealed class FakeCatalogApi : IManagementApiClient
{
    public const string TalentsHref = "/api/v1/talents";
    private const string SkillsHref = "/api/v1/skills";
    private const string CardFlagsHref = "/api/v1/skill-card-flags";
    public const string SpeciesHref = "/api/v1/species";
    public const string CharacterTypesHref = "/api/v1/character-types";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public bool CanWrite { get; init; } = true;

    public List<FakeTalent> Talents { get; } = [];

    public List<FakeSkill> Skills { get; } = [];

    public List<FakeCardFlag> CardFlags { get; } = [];

    public List<FakeCategory> Species { get; } = [];

    public List<FakeCategory> CharacterTypes { get; } = [];

    public List<Submission> Submissions { get; } = [];

    /// <summary>One-shot failures for the next submission of the named action.</summary>
    public Dictionary<string, Exception> SubmitFailures { get; } = [];

    public Exception? GetFailure { get; set; }

    /// <summary>Awaited before answering a GET, so a test can hold back chosen responses.</summary>
    public Func<string, Task>? GetGate { get; set; }

    public FakeTalent AddTalent(string name, bool isArchived = false)
    {
        var talent = new FakeTalent(Guid.NewGuid(), name) { IsArchived = isArchived };
        Talents.Add(talent);
        return talent;
    }

    public FakeCategory AddSpecies(string name, bool isArchived = false) => AddCategory(Species, name, isArchived);

    public FakeCategory AddCharacterType(string name, bool isArchived = false) => AddCategory(CharacterTypes, name, isArchived);

    public FakeSkill AddSkill(string name, params FakeTalent[] talents)
    {
        var skill = new FakeSkill(Guid.NewGuid(), name);
        skill.TalentIds.AddRange(talents.Select(talent => talent.Id));
        Skills.Add(skill);
        return skill;
    }

    public async Task<SirenEntity> GetResourceAsync(
        string apiBaseUrl,
        string href,
        string locale,
        CancellationToken cancellationToken = default)
    {
        if (GetGate is { } gate)
        {
            await gate(href);
        }

        if (GetFailure is { } failure)
        {
            throw failure;
        }

        var parts = href.Split('?');
        var includeArchived = parts.Length > 1 && parts[1] == "includeArchived=true";
        var segments = parts[0].Split('/', StringSplitOptions.RemoveEmptyEntries);
        return segments switch
        {
            ["api", "v1", "talents"] => TalentCollection(includeArchived),
            ["api", "v1", "talents", var id] => TalentEntity(FindTalent(id)),
            ["api", "v1", "talents", var id, "skills"] => SkillCollection(
                $"{TalentsHref}/{id}/skills",
                FindTalent(id).Id,
                includeArchived),
            ["api", "v1", "skills"] => SkillCollection(SkillsHref, null, includeArchived),
            ["api", "v1", "skills", var id] => SkillEntity(FindSkill(id)),
            ["api", "v1", "skill-card-flags"] => CardFlagCollection(),
            ["api", "v1", var segment] when segment is "species" or "character-types" => CategoryCollection(segment, includeArchived),
            ["api", "v1", var segment, var id] when segment is "species" or "character-types" => CategoryEntity(segment, FindCategory(segment, id)),
            _ => throw new ManagementApiException("errors.notFound", HttpStatusCode.NotFound)
        };
    }

    public Task<SirenEntity> SubmitActionAsync(
        string apiBaseUrl,
        SirenAction action,
        JsonElement? body,
        string locale,
        CancellationToken cancellationToken = default)
    {
        Submissions.Add(new Submission(action.Name, body?.GetRawText()));
        if (SubmitFailures.Remove(action.Name, out var failure))
        {
            return Task.FromException<SirenEntity>(failure);
        }

        return Task.FromResult(Apply(action, body));
    }

    public Task<ManagementSession> SignInAsync(
        string apiBaseUrl,
        string userName,
        string password,
        string locale,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new ManagementSession(userName, "administrator", DateTimeOffset.UtcNow.AddHours(1)));

    public Task SignOutAsync(string apiBaseUrl, string locale, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task<byte[]> DownloadActionAsync(
        string apiBaseUrl,
        SirenAction action,
        JsonElement body,
        string mediaType,
        string locale,
        CancellationToken cancellationToken = default) =>
        Task.FromException<byte[]>(new NotSupportedException("This fake prints no files."));

    public Task<byte[]> GetFileAsync(string apiBaseUrl, string href, string mediaType, string locale,
        CancellationToken cancellationToken = default) =>
        Task.FromException<byte[]>(new NotSupportedException("This fake serves no files."));

    public Task<byte[]> GetImageAsync(string apiBaseUrl, string href, string locale, CancellationToken cancellationToken = default) =>
        Task.FromException<byte[]>(new NotSupportedException("The talent catalog has no images."));

    public Task<ManagementSession> RenewSessionAsync(
        string apiBaseUrl,
        string locale,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new ManagementSession("operator", "administrator", DateTimeOffset.UtcNow.AddHours(1)));

    public Task<ApiDiscovery> DiscoverAsync(string apiBaseUrl, string locale, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ApiDiscovery(
            new SirenEntity { Class = ["api"], Properties = JsonSerializer.SerializeToElement(new { title = "Administration" }) },
            [
                new SirenLink { Rel = [SirenRelations.Navigation, SirenRelations.Talents], Href = TalentsHref, Title = "Talents" },
                new SirenLink
                {
                    Rel = [SirenRelations.Navigation, SirenRelations.Species],
                    Href = SpeciesHref,
                    Title = "Species and character types"
                }
            ]));

    private SirenEntity Apply(SirenAction action, JsonElement? body)
    {
        var segments = action.Href.Split('/', StringSplitOptions.RemoveEmptyEntries);
        switch (action.Name)
        {
            case "create-talent":
                var created = new FakeTalent(Guid.NewGuid(), body!.Value.GetProperty("name").GetString()!)
                {
                    Description = OptionalString(body.Value, "description")
                };
                ApplyTalentPrerequisites(created, body.Value);
                Talents.Add(created);
                return TalentEntity(created);
            case "update-talent":
                var talent = FindTalent(segments[3]);
                RequireVersion(body!.Value, talent.Version);
                talent.Name = body.Value.GetProperty("name").GetString()!;
                talent.Description = OptionalString(body.Value, "description");
                ApplyTalentPrerequisites(talent, body.Value);
                talent.Version++;
                return TalentEntity(talent);
            case "archive-talent" or "unarchive-talent":
                var archivedTalent = FindTalent(segments[3]);
                archivedTalent.IsArchived = action.Name == "archive-talent";
                archivedTalent.Version++;
                return TalentEntity(archivedTalent);
            case "create-skill":
                var skill = new FakeSkill(Guid.NewGuid(), string.Empty);
                ApplySkill(skill, body!.Value);
                Skills.Add(skill);
                return SkillEntity(skill);
            case "update-skill":
                var edited = FindSkill(segments[3]);
                RequireVersion(body!.Value, edited.Version);
                ApplySkill(edited, body.Value);
                edited.Version++;
                return SkillEntity(edited);
            case "archive-skill" or "unarchive-skill":
                var archivedSkill = FindSkill(segments[3]);
                archivedSkill.IsArchived = action.Name == "archive-skill";
                archivedSkill.Version++;
                return SkillEntity(archivedSkill);
            case "create-species" or "create-character-type":
                var list = ListOf(segments[2]);
                var entry = new FakeCategory(Guid.NewGuid(), string.Empty);
                ApplyCategory(entry, body!.Value);
                list.Add(entry);
                return CategoryEntity(segments[2], entry);
            case "update-species" or "update-character-type":
                var editedEntry = FindCategory(segments[2], segments[3]);
                RequireVersion(body!.Value, editedEntry.Version);
                ApplyCategory(editedEntry, body.Value);
                editedEntry.Version++;
                return CategoryEntity(segments[2], editedEntry);
            case "archive-species" or "unarchive-species" or "archive-character-type" or "unarchive-character-type":
                var archived = FindCategory(segments[2], segments[3]);
                archived.IsArchived = action.Name.StartsWith("archive-", StringComparison.Ordinal);
                archived.Version++;
                return CategoryEntity(segments[2], archived);
            default:
                throw new ManagementApiException("errors.notFound", HttpStatusCode.NotFound);
        }
    }

    private static FakeCategory AddCategory(List<FakeCategory> list, string name, bool isArchived)
    {
        var entry = new FakeCategory(Guid.NewGuid(), name) { IsArchived = isArchived };
        list.Add(entry);
        return entry;
    }

    private List<FakeCategory> ListOf(string segment) => segment == "species" ? Species : CharacterTypes;

    private FakeCategory FindCategory(string segment, string id) =>
        ListOf(segment).SingleOrDefault(entry => entry.Id == Guid.Parse(id))
        ?? throw new ManagementApiException("errors.notFound", HttpStatusCode.NotFound);

    private static void ApplyCategory(FakeCategory entry, JsonElement body)
    {
        entry.Name = body.GetProperty("name").GetString()!;
        entry.TalentLimit = body.TryGetProperty("talentLimit", out var limit) && limit.ValueKind == JsonValueKind.Number
            ? limit.GetInt32()
            : null;
        entry.BaselineTalentId = body.TryGetProperty("baselineTalentId", out var talent) && talent.ValueKind == JsonValueKind.String
            ? talent.GetGuid()
            : null;
        entry.BaselineSkills = body.TryGetProperty("baselineSkills", out var skills)
            ? skills.EnumerateArray().Select(skill => (skill.GetProperty("skillId").GetGuid(), skill.GetProperty("count").GetInt32())).ToList()
            : [];
    }

    private static void ApplyTalentPrerequisites(FakeTalent talent, JsonElement body)
    {
        talent.SpeciesIds = Ids(body, "speciesIds");
        talent.CharacterTypeIds = Ids(body, "characterTypeIds");
        talent.PrerequisiteGroups = body.TryGetProperty("prerequisiteGroups", out var groups)
            ? groups.EnumerateArray().Select(group => group.EnumerateArray().Select(id => id.GetGuid()).ToArray()).ToList()
            : [];
    }

    private static List<Guid> Ids(JsonElement body, string name) =>
        body.TryGetProperty(name, out var ids) ? ids.EnumerateArray().Select(id => id.GetGuid()).ToList() : [];

    private SirenEntity CategoryCollection(string segment, bool includeArchived)
    {
        var path = $"/api/v1/{segment}";
        var single = segment == "species" ? "species" : "character-type";
        return new SirenEntity
        {
            Class = [$"{segment}-collection"],
            Properties = Json(new
            {
                list = segment == "species" ? "species" : "characterType",
                title = segment == "species" ? "Species" : "Character types",
                includesArchived = includeArchived
            }),
            Entities = ListOf(segment)
                .Where(entry => includeArchived || !entry.IsArchived)
                .OrderBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
                .Select(entry => new SirenSubEntity { Rel = ["item"], Href = $"{path}/{entry.Id:D}", Properties = CategoryProperties(entry) })
                .ToArray(),
            Links =
            [
                .. FilterLinks(path),
                new SirenLink
                {
                    Rel = [segment == "species" ? SirenRelations.CharacterTypes : SirenRelations.Species],
                    Href = segment == "species" ? CharacterTypesHref : SpeciesHref
                },
                new SirenLink { Rel = [SirenRelations.Talents], Href = TalentsHref },
                new SirenLink { Rel = [SirenRelations.Skills], Href = SkillsHref }
            ],
            Actions = CanWrite ? [Action($"create-{single}", path, "POST")] : null
        };
    }

    private SirenEntity CategoryEntity(string segment, FakeCategory entry)
    {
        var href = $"/api/v1/{segment}/{entry.Id:D}";
        var single = segment == "species" ? "species" : "character-type";
        return new SirenEntity
        {
            Class = [single],
            Properties = CategoryProperties(entry),
            Actions = CanWrite
                ?
                [
                    Action($"update-{single}", href, "PUT"),
                    entry.IsArchived
                        ? Action($"unarchive-{single}", $"{href}/unarchive", "POST")
                        : Action($"archive-{single}", $"{href}/archive", "POST")
                ]
                : null
        };
    }

    private JsonElement CategoryProperties(FakeCategory entry)
    {
        var baseline = Talents.SingleOrDefault(talent => talent.Id == entry.BaselineTalentId);
        return Json(new
        {
            entryId = entry.Id,
            name = entry.Name,
            talentLimit = entry.TalentLimit,
            baselineTalentId = entry.BaselineTalentId,
            baselineTalentName = baseline?.Name,
            isBaselineTalentArchived = baseline?.IsArchived ?? false,
            baselineSkills = entry.BaselineSkills
                .Select(given => (Given: given, Skill: Skills.Single(skill => skill.Id == given.SkillId)))
                .OrderBy(pair => pair.Skill.Name, StringComparer.Ordinal)
                .Select(pair => new
                {
                    skillId = pair.Skill.Id,
                    name = pair.Skill.Name,
                    count = pair.Given.Count,
                    isArchived = pair.Skill.IsArchived,
                    givesExtraTalent = false
                })
                .ToArray(),
            isArchived = entry.IsArchived,
            version = entry.Version
        });
    }

    private static void RequireVersion(JsonElement body, long current)
    {
        if (body.GetProperty("version").GetInt64() != current)
        {
            throw new ManagementApiException("errors.staleVersion", HttpStatusCode.Conflict);
        }
    }

    private static string? OptionalString(JsonElement body, string name) =>
        body.TryGetProperty(name, out var value) ? value.GetString() : null;

    private static void ApplySkill(FakeSkill skill, JsonElement body)
    {
        skill.Name = body.GetProperty("name").GetString()!;
        skill.Description = OptionalString(body, "description");
        skill.Cost = body.GetProperty("cost").GetInt32();
        skill.TalentIds.Clear();
        skill.TalentIds.AddRange(body.GetProperty("talentIds").EnumerateArray().Select(id => id.GetGuid()));
        skill.GameFlags.Clear();
        skill.GameFlags.AddRange(body.GetProperty("gameFlags").EnumerateArray().Select(flag => flag.GetString()!));
        skill.CardFlagIds.Clear();
        skill.CardFlagIds.AddRange(body.GetProperty("cardFlagIds").EnumerateArray().Select(id => id.GetGuid()));
        skill.PrerequisiteGroups.Clear();
        skill.PrerequisiteGroups.AddRange(body.GetProperty("prerequisiteGroups").EnumerateArray()
            .Select(group => group.EnumerateArray().Select(id => id.GetGuid()).ToArray()));
    }

    private FakeTalent FindTalent(string id) =>
        Talents.SingleOrDefault(talent => talent.Id == Guid.Parse(id))
        ?? throw new ManagementApiException("errors.notFound", HttpStatusCode.NotFound);

    private FakeSkill FindSkill(string id) =>
        Skills.SingleOrDefault(skill => skill.Id == Guid.Parse(id))
        ?? throw new ManagementApiException("errors.notFound", HttpStatusCode.NotFound);

    private SirenEntity TalentCollection(bool includeArchived) =>
        new()
        {
            Class = ["talent-collection"],
            Properties = Json(new { title = "Talents", includesArchived = includeArchived }),
            Entities = Talents
                .Where(talent => includeArchived || !talent.IsArchived)
                .Select(talent => new SirenSubEntity
                {
                    Rel = ["item"],
                    Href = TalentHref(talent),
                    Properties = TalentProperties(talent),
                    Links = [new SirenLink { Rel = [SirenRelations.Skills], Href = $"{TalentHref(talent)}/skills" }]
                })
                .ToArray(),
            Links =
            [
                .. FilterLinks(TalentsHref),
                new SirenLink { Rel = [SirenRelations.Skills], Href = SkillsHref },
                new SirenLink { Rel = [SirenRelations.CardFlags], Href = CardFlagsHref },
                new SirenLink { Rel = [SirenRelations.Species], Href = SpeciesHref },
                new SirenLink { Rel = [SirenRelations.CharacterTypes], Href = CharacterTypesHref }
            ],
            Actions = CanWrite ? [Action("create-talent", TalentsHref, "POST")] : null
        };

    private SirenEntity TalentEntity(FakeTalent talent) =>
        new()
        {
            Class = ["talent"],
            Properties = TalentProperties(talent),
            Actions = CanWrite
                ?
                [
                    Action("update-talent", TalentHref(talent), "PUT"),
                    talent.IsArchived
                        ? Action("unarchive-talent", $"{TalentHref(talent)}/unarchive", "POST")
                        : Action("archive-talent", $"{TalentHref(talent)}/archive", "POST")
                ]
                : null
        };

    private SirenEntity SkillCollection(string path, Guid? talentId, bool includeArchived) =>
        new()
        {
            Class = ["skill-collection"],
            Properties = Json(new
            {
                title = "Skills",
                includesArchived = includeArchived,
                gameFlags = new[]
                {
                    new { name = "accessHacking", title = "Access Hacking" },
                    new { name = "improvesHacking", title = "Improves Hacking" },
                    new { name = "givesRemoteHacking", title = "Gives Remote Hacking" }
                }
            }),
            Entities = Skills
                .Where(skill => talentId is not { } id || skill.TalentIds.Contains(id))
                .Where(skill => includeArchived || !skill.IsArchived)
                .Select(skill => new SirenSubEntity { Rel = ["item"], Href = SkillHref(skill), Properties = SkillProperties(skill) })
                .ToArray(),
            Links =
            [
                .. FilterLinks(path),
                new SirenLink { Rel = [SirenRelations.Talents], Href = TalentsHref },
                new SirenLink { Rel = [SirenRelations.CardFlags], Href = CardFlagsHref }
            ],
            Actions = CanWrite ? [Action("create-skill", SkillsHref, "POST")] : null
        };

    private SirenEntity SkillEntity(FakeSkill skill) =>
        new()
        {
            Class = ["skill"],
            Properties = SkillProperties(skill),
            Actions = CanWrite
                ?
                [
                    Action("update-skill", SkillHref(skill), "PUT"),
                    skill.IsArchived
                        ? Action("unarchive-skill", $"{SkillHref(skill)}/unarchive", "POST")
                        : Action("archive-skill", $"{SkillHref(skill)}/archive", "POST")
                ]
                : null
        };

    private SirenEntity CardFlagCollection() =>
        new()
        {
            Class = ["card-flag-collection"],
            Properties = Json(new
            {
                title = "Card flags",
                cardFlags = CardFlags.Select(flag => new { cardFlagId = flag.Id, name = flag.Name }).ToArray()
            })
        };

    private static SirenLink[] FilterLinks(string path) =>
    [
        new SirenLink { Rel = [SirenRelations.WithArchived], Href = $"{path}?includeArchived=true" },
        new SirenLink { Rel = [SirenRelations.WithoutArchived], Href = path }
    ];

    private static SirenAction Action(string name, string href, string method) =>
        new() { Name = name, Href = href, Method = method, Type = "application/json" };

    private static string TalentHref(FakeTalent talent) => $"{TalentsHref}/{talent.Id:D}";

    private static string SkillHref(FakeSkill skill) => $"{SkillsHref}/{skill.Id:D}";

    private static JsonElement TalentProperties(FakeTalent talent) =>
        Json(new
        {
            talentId = talent.Id,
            name = talent.Name,
            description = talent.Description,
            speciesIds = talent.SpeciesIds,
            characterTypeIds = talent.CharacterTypeIds,
            prerequisiteGroups = talent.PrerequisiteGroups,
            isArchived = talent.IsArchived,
            version = talent.Version
        });

    private static JsonElement SkillProperties(FakeSkill skill) =>
        Json(new
        {
            skillId = skill.Id,
            name = skill.Name,
            description = skill.Description,
            cost = skill.Cost,
            isMultiPurchase = skill.IsMultiPurchase,
            isAdvanced = skill.IsAdvanced,
            talentIds = skill.TalentIds,
            gameFlags = skill.GameFlags,
            cardFlagIds = skill.CardFlagIds,
            prerequisiteGroups = skill.PrerequisiteGroups,
            isArchived = skill.IsArchived,
            version = skill.Version
        });

    private static JsonElement Json(object value) => JsonSerializer.SerializeToElement(value, JsonOptions);
}

internal sealed record Submission(string ActionName, string? Body);

internal sealed record FakeCardFlag(Guid Id, string Name);

internal sealed class FakeTalent(Guid id, string name)
{
    public Guid Id { get; } = id;

    public string Name { get; set; } = name;

    public string? Description { get; set; }

    public List<Guid> SpeciesIds { get; set; } = [];

    public List<Guid> CharacterTypeIds { get; set; } = [];

    public List<Guid[]> PrerequisiteGroups { get; set; } = [];

    public bool IsArchived { get; set; }

    public long Version { get; set; } = 1;
}

internal sealed class FakeCategory(Guid id, string name)
{
    public Guid Id { get; } = id;

    public string Name { get; set; } = name;

    public int? TalentLimit { get; set; }

    public Guid? BaselineTalentId { get; set; }

    public List<(Guid SkillId, int Count)> BaselineSkills { get; set; } = [];

    public bool IsArchived { get; set; }

    public long Version { get; set; } = 1;
}

internal sealed class FakeSkill(Guid id, string name)
{
    public Guid Id { get; } = id;

    public string Name { get; set; } = name;

    public string? Description { get; set; }

    public int Cost { get; set; }

    public bool IsMultiPurchase { get; set; }

    public bool IsAdvanced { get; set; }

    public List<Guid> TalentIds { get; } = [];

    public List<string> GameFlags { get; } = [];

    public List<Guid> CardFlagIds { get; } = [];

    public List<Guid[]> PrerequisiteGroups { get; } = [];

    public bool IsArchived { get; set; }

    public long Version { get; set; } = 1;
}
