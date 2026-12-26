using System.Globalization;
using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Tests.ViewModels.Items;
using SciFiLarpNetwork.Management.Tests.ViewModels.Skills;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.Substances;

/// <summary>
/// An in-memory substance catalog that answers with the same Siren shape, links and actions as the backend. Pages hold
/// two substances so paging is easy to reach.
/// </summary>
internal sealed class FakeSubstanceApi : IManagementApiClient
{
    public const string SubstancesHref = "/api/v1/substances";
    private const string TypesHref = "/api/v1/substance-types";
    private const string RaritiesHref = "/api/v1/rarities";
    private const string CardsHref = "/api/v1/substance-cards";
    private const string ImagesHref = "/api/v1/substance-images";
    private const string CopiesHref = "/api/v1/substance-copies";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly string[] Roles = ["ingredient", "medicine", "toxin", "drug"];
    private static readonly string[] UseModes = ["inert", "contact", "ingestion", "inhalation", "injection"];

    public bool CanWrite { get; init; } = true;

    public List<FakeSubstanceType> Types { get; } = [];

    public List<FakeCatalogEntry> Rarities { get; } = [];

    public List<FakeSubstance> Substances { get; } = [];

    public List<FakeSubstanceCopy> Copies { get; } = [];

    public Dictionary<Guid, byte[]> Images { get; } = [];

    public List<Submission> Submissions { get; } = [];

    /// <summary>One-shot failures for the next submission of the named action.</summary>
    public Dictionary<string, Exception> SubmitFailures { get; } = [];

    /// <summary>When set, every load fails with it.</summary>
    public Exception? LoadFailure { get; set; }

    public FakeSubstanceType AddType(string name, string role, bool isArchived = false)
    {
        var type = new FakeSubstanceType(Guid.NewGuid(), name, role) { IsArchived = isArchived };
        Types.Add(type);
        return type;
    }

    public FakeCatalogEntry AddRarity(string name, bool isArchived = false)
    {
        var rarity = new FakeCatalogEntry(Guid.NewGuid(), name) { IsArchived = isArchived };
        Rarities.Add(rarity);
        return rarity;
    }

    public FakeSubstance AddSubstance(string name, FakeSubstanceType? type = null, bool isArchived = false)
    {
        var chosen = type ?? Types.FirstOrDefault(candidate => candidate.Role == "medicine") ?? AddType("Cure", "medicine");
        var substance = new FakeSubstance(Guid.NewGuid(), name, chosen.Id, (Rarities.FirstOrDefault() ?? AddRarity("Common")).Id)
        {
            IsArchived = isArchived
        };
        Substances.Add(substance);
        return substance;
    }

    public FakeSubstance AddIngredient(string name) =>
        AddSubstance(name, Types.FirstOrDefault(type => type.Role == "ingredient") ?? AddType("Salt", "ingredient"));

    public FakeSubstanceCopy AddCopy(FakeSubstance substance, bool isActive = true, Guid? printId = null)
    {
        var copy = new FakeSubstanceCopy(Guid.NewGuid(), substance.Id, printId ?? Guid.NewGuid()) { IsActive = isActive };
        Copies.Add(copy);
        return copy;
    }

    public Task<SirenEntity> GetResourceAsync(string apiBaseUrl, string href, string locale, CancellationToken cancellationToken = default)
    {
        if (LoadFailure is { } failure)
        {
            return Task.FromException<SirenEntity>(failure);
        }

        var parts = href.Split('?');
        var query = parts.Length > 1
            ? parts[1].Split('&').Select(pair => pair.Split('=')).ToDictionary(pair => pair[0], pair => Uri.UnescapeDataString(pair[1]))
            : [];
        var segments = parts[0].Split('/', StringSplitOptions.RemoveEmptyEntries);
        return Task.FromResult(segments switch
        {
            ["api", "v1", "substances"] => SubstanceCollection(query),
            ["api", "v1", "substances", var id] => SubstanceEntity(FindSubstance(id)),
            ["api", "v1", "substances", var id, "copies"] => CopyCollection(FindSubstance(id)),
            ["api", "v1", "substance-types"] => TypeCollection(query.ContainsKey("includeArchived")),
            ["api", "v1", "substance-types", var id] => TypeEntity(FindType(id)),
            ["api", "v1", "rarities"] => RarityCollection(query.ContainsKey("includeArchived")),
            _ => throw new ManagementApiException("errors.notFound", HttpStatusCode.NotFound)
        });
    }

    public Task<byte[]> GetImageAsync(string apiBaseUrl, string href, string locale, CancellationToken cancellationToken = default) =>
        Images.TryGetValue(Guid.Parse(href.Split('/')[^1]), out var image)
            ? Task.FromResult(image)
            : Task.FromException<byte[]>(new ManagementApiException("errors.notFound", HttpStatusCode.NotFound));

    public Task<byte[]> GetFileAsync(string apiBaseUrl, string href, string mediaType, string locale,
        CancellationToken cancellationToken = default) =>
        Task.FromException<byte[]>(new NotSupportedException("This fake serves no files."));

    public Task<byte[]> DownloadActionAsync(string apiBaseUrl, SirenAction action, JsonElement body, string mediaType, string locale,
        CancellationToken cancellationToken = default)
    {
        Submissions.Add(new Submission(action.Name, body.GetRawText()));
        if (SubmitFailures.Remove(action.Name, out var failure))
        {
            return Task.FromException<byte[]>(failure);
        }

        if (action.Name == "print-substance-cards" && Copies.All(copy => copy.PrintId != body.GetProperty("printId").GetGuid()))
        {
            var printId = body.GetProperty("printId").GetGuid();
            var copies = body.GetProperty("copiesPerSubstance").GetInt32();
            foreach (var substanceId in body.GetProperty("substanceIds").EnumerateArray().Select(id => id.GetGuid()))
            {
                for (var index = 0; index < copies; index++)
                {
                    AddCopy(Substances.Single(substance => substance.Id == substanceId), printId: printId);
                }
            }
        }

        return Task.FromResult<byte[]>([0x25, 0x50, 0x44, 0x46]);
    }

    public Task<SirenEntity> SubmitActionAsync(string apiBaseUrl, SirenAction action, JsonElement? body, string locale,
        CancellationToken cancellationToken = default)
    {
        Submissions.Add(new Submission(action.Name, body?.GetRawText()));
        return SubmitFailures.Remove(action.Name, out var failure)
            ? Task.FromException<SirenEntity>(failure)
            : Task.FromResult(Apply(action, body));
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
            [new SirenLink { Rel = [SirenRelations.Navigation, SirenRelations.Substances], Href = SubstancesHref, Title = "Substances" }]));

    private SirenEntity Apply(SirenAction action, JsonElement? body)
    {
        var segments = action.Href.Split('/', StringSplitOptions.RemoveEmptyEntries);
        switch (action.Name)
        {
            case "create-substance":
                var created = new FakeSubstance(Guid.NewGuid(), string.Empty, Guid.Empty, Guid.Empty);
                ApplyDetails(created, body!.Value);
                if (body.Value.TryGetProperty("ingredients", out var ingredients))
                {
                    created.Ingredients.AddRange(ingredients.EnumerateArray()
                        .Select(ingredient => (ingredient.GetProperty("substanceId").GetGuid(), ingredient.GetProperty("quantity").GetInt32())));
                }

                if (body.Value.TryGetProperty("clonedFromSubstanceId", out var source))
                {
                    created.ImageId = Substances.Single(substance => substance.Id == source.GetGuid()).ImageId;
                }

                Substances.Add(created);
                return SubstanceEntity(created);
            case "update-substance":
                var updated = FindSubstance(segments[3]);
                RequireVersion(body!.Value, updated.Version);
                ApplyDetails(updated, body.Value);
                updated.Version++;
                return SubstanceEntity(updated);
            case "archive-substance" or "unarchive-substance":
                var toggled = FindSubstance(segments[3]);
                toggled.IsArchived = action.Name == "archive-substance";
                toggled.Version++;
                return SubstanceEntity(toggled);
            case "set-substance-image" or "remove-substance-image":
                var withImage = FindSubstance(segments[3]);
                RequireVersion(body!.Value, withImage.Version);
                withImage.ImageId = null;
                if (action.Name == "set-substance-image")
                {
                    withImage.ImageId = Guid.NewGuid();
                    Images[withImage.ImageId.Value] = body.Value.GetProperty("content").GetBytesFromBase64();
                }

                withImage.Version++;
                return SubstanceEntity(withImage);
            case "add-substance-ingredient":
                var parent = FindSubstance(segments[3]);
                RequireVersion(body!.Value, parent.Version);
                parent.Ingredients.Add((body.Value.GetProperty("substanceId").GetGuid(), body.Value.GetProperty("quantity").GetInt32()));
                parent.Version++;
                return SubstanceEntity(parent);
            case "change-ingredient-quantity" or "remove-substance-ingredient":
                var owner = FindSubstance(segments[3]);
                RequireVersion(body!.Value, owner.Version);
                var ingredientId = Guid.Parse(segments[5]);
                var index = owner.Ingredients.FindIndex(ingredient => ingredient.SubstanceId == ingredientId);
                if (action.Name == "remove-substance-ingredient")
                {
                    owner.Ingredients.RemoveAt(index);
                }
                else
                {
                    owner.Ingredients[index] = (ingredientId, body.Value.GetProperty("quantity").GetInt32());
                }

                owner.Version++;
                return SubstanceEntity(owner);
            case "deactivate-substance-copy" or "reactivate-substance-copy":
                var copy = Copies.Single(candidate => candidate.Id == Guid.Parse(segments[3]));
                copy.IsActive = action.Name == "reactivate-substance-copy";
                return new SirenEntity { Class = ["substance-copy"], Properties = CopyProperties(copy) };
            case "create-substance-type":
                var type = AddType(body!.Value.GetProperty("name").GetString()!, body.Value.GetProperty("role").GetString()!);
                return TypeEntity(type);
            case "rename-substance-type":
                var renamed = FindType(segments[3]);
                RequireVersion(body!.Value, renamed.Version);
                renamed.Name = body.Value.GetProperty("name").GetString()!;
                renamed.Version++;
                return TypeEntity(renamed);
            case "archive-substance-type" or "unarchive-substance-type":
                var archivable = FindType(segments[3]);
                archivable.IsArchived = action.Name == "archive-substance-type";
                archivable.Version++;
                return TypeEntity(archivable);
            default:
                throw new ManagementApiException("errors.notFound", HttpStatusCode.NotFound);
        }
    }

    private static void ApplyDetails(FakeSubstance substance, JsonElement body)
    {
        substance.Name = body.GetProperty("name").GetString()!;
        substance.SubstanceTypeId = body.GetProperty("substanceTypeId").GetGuid();
        substance.RarityId = body.GetProperty("rarityId").GetGuid();
        substance.Description = body.TryGetProperty("description", out var description) ? description.GetString() : null;
        substance.Effect = body.TryGetProperty("effect", out var effect) ? effect.GetString() : null;
        substance.Cost = body.GetProperty("cost").GetInt32();
        substance.RecipeLevel = body.GetProperty("recipeLevel").GetInt32();
        substance.ExpiresOn = body.TryGetProperty("expiresOn", out var expires)
            ? DateOnly.Parse(expires.GetString()!, CultureInfo.InvariantCulture)
            : null;
        substance.UseMode = body.GetProperty("useMode").GetString()!;
        substance.Efficacy = body.GetProperty("efficacy").GetInt32();
    }

    private static void RequireVersion(JsonElement body, long version)
    {
        if (body.GetProperty("version").GetInt64() != version)
        {
            throw new ManagementApiException("errors.staleVersion", HttpStatusCode.Conflict);
        }
    }

    private FakeSubstance FindSubstance(string id) =>
        Substances.SingleOrDefault(substance => substance.Id == Guid.Parse(id))
        ?? throw new ManagementApiException("errors.notFound", HttpStatusCode.NotFound);

    private FakeSubstanceType FindType(string id) =>
        Types.SingleOrDefault(type => type.Id == Guid.Parse(id)) ?? throw new ManagementApiException("errors.notFound", HttpStatusCode.NotFound);

    private string RoleOf(FakeSubstance substance) => Types.Single(type => type.Id == substance.SubstanceTypeId).Role;

    private SirenEntity SubstanceCollection(Dictionary<string, string> query)
    {
        var page = query.TryGetValue("page", out var number) ? int.Parse(number, CultureInfo.InvariantCulture) : 1;
        var matching = Substances
            .Where(substance => query.ContainsKey("includeArchived") || !substance.IsArchived)
            .Where(substance => !query.TryGetValue("substanceTypeId", out var typeId) || substance.SubstanceTypeId == Guid.Parse(typeId))
            .Where(substance => !query.TryGetValue("search", out var search) || substance.Name.Contains(search, StringComparison.OrdinalIgnoreCase))
            .Where(substance => !query.TryGetValue("role", out var role) || RoleOf(substance) == role)
            .OrderBy(substance => substance.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        const int pageSize = 2;
        var pageCount = Math.Max(1, (matching.Length + pageSize - 1) / pageSize);
        var links = new List<SirenLink>
        {
            new() { Rel = ["self"], Href = PageHref(query, page) },
            new() { Rel = [SirenRelations.SubstanceTypes], Href = TypesHref },
            new() { Rel = [SirenRelations.Rarities], Href = RaritiesHref }
        };
        if (page < pageCount)
        {
            links.Add(new SirenLink { Rel = [SirenRelations.Next], Href = PageHref(query, page + 1) });
        }

        if (page > 1)
        {
            links.Add(new SirenLink { Rel = [SirenRelations.Previous], Href = PageHref(query, page - 1) });
        }

        var actions = new List<SirenAction>
        {
            new()
            {
                Name = "search-substances",
                Href = SubstancesHref,
                Method = "GET",
                Fields =
                [
                    new SirenField { Name = "search" }, new SirenField { Name = "substanceTypeId" },
                    new SirenField { Name = "includeArchived" }, new SirenField { Name = "role" }
                ]
            },
            Action("preview-substance-cards", $"{CardsHref}/preview", "POST")
        };
        if (CanWrite)
        {
            actions.Add(Action("create-substance", SubstancesHref, "POST"));
            actions.Add(Action("print-substance-cards", $"{CardsHref}/print", "POST"));
            actions.Add(Action("reprint-substance-cards", $"{CardsHref}/reprint", "POST"));
            actions.Add(Action("reprint-substance-print", $"{CardsHref}/reprint-print", "POST"));
        }

        return new SirenEntity
        {
            Class = ["substance-collection"],
            Properties = Json(new
            {
                title = "Substances",
                description = "Substances",
                includesArchived = query.ContainsKey("includeArchived"),
                pageNumber = page,
                pageCount,
                totalCount = matching.Length,
                maximumNameLength = 64,
                maximumTextLength = 4000,
                maximumCost = 999_999,
                maximumEfficacy = 999,
                maximumQuantity = 99,
                maximumIngredients = 20,
                maximumCopiesPerSubstance = 50,
                maximumCards = 200,
                maximumImageByteCount = 2 * 1024 * 1024,
                useModes = UseModes
            }),
            Entities =
            [
                .. matching.Skip((page - 1) * pageSize).Take(pageSize).Select(substance => new SirenSubEntity
                {
                    Rel = ["item"],
                    Href = SubstanceHref(substance),
                    Properties = SubstanceProperties(substance)
                })
            ],
            Links = links,
            Actions = actions
        };
    }

    private static string PageHref(Dictionary<string, string> query, int page)
    {
        var parameters = query.Where(pair => pair.Key != "page").Select(pair => $"{pair.Key}={Uri.EscapeDataString(pair.Value)}").ToList();
        if (page > 1)
        {
            parameters.Add($"page={page}");
        }

        return parameters.Count == 0 ? SubstancesHref : $"{SubstancesHref}?{string.Join('&', parameters)}";
    }

    private SirenEntity SubstanceEntity(FakeSubstance substance)
    {
        var href = SubstanceHref(substance);
        var actions = new List<SirenAction>
        {
            Action("update-substance", href, "PUT"),
            Action(substance.IsArchived ? "unarchive-substance" : "archive-substance",
                $"{href}/{(substance.IsArchived ? "unarchive" : "archive")}", "POST"),
            Action("set-substance-image", $"{href}/image", "PUT")
        };
        if (RoleOf(substance) != "ingredient")
        {
            actions.Add(Action("add-substance-ingredient", $"{href}/ingredients", "POST"));
        }

        if (substance.ImageId is not null)
        {
            actions.Add(Action("remove-substance-image", $"{href}/image", "DELETE"));
        }

        return new SirenEntity
        {
            Class = ["substance"],
            Properties = SubstanceProperties(substance),
            Entities =
            [
                .. substance.Ingredients.Select(ingredient => new SirenSubEntity
                {
                    Rel = [SirenRelations.Ingredient],
                    Href = $"{SubstancesHref}/{ingredient.SubstanceId:D}",
                    Properties = IngredientProperties(ingredient),
                    Actions = CanWrite
                        ?
                        [
                            Action("change-ingredient-quantity", $"{href}/ingredients/{ingredient.SubstanceId:D}", "PUT"),
                            Action("remove-substance-ingredient", $"{href}/ingredients/{ingredient.SubstanceId:D}", "DELETE")
                        ]
                        : null
                })
            ],
            Links =
            [
                new SirenLink { Rel = ["self"], Href = href },
                new SirenLink { Rel = [SirenRelations.SubstanceCopies], Href = $"{href}/copies" },
                .. substance.ImageId is { } imageId
                    ? [new SirenLink { Rel = [SirenRelations.SubstanceImage], Href = $"{ImagesHref}/{imageId:D}" }]
                    : Array.Empty<SirenLink>()
            ],
            Actions = CanWrite ? actions : null
        };
    }

    private SirenEntity CopyCollection(FakeSubstance substance) =>
        new()
        {
            Class = ["substance-copy-collection"],
            Properties = Json(new { title = "Copies", substanceId = substance.Id, copyCount = Copies.Count(copy => copy.SubstanceId == substance.Id) }),
            Entities =
            [
                .. Copies.Where(copy => copy.SubstanceId == substance.Id)
                    .OrderByDescending(copy => Copies.FindIndex(candidate => candidate.PrintId == copy.PrintId))
                    .Select(copy => new SirenSubEntity
                    {
                        Rel = ["item"],
                        Href = $"{CopiesHref}/{copy.Id:D}",
                        Properties = CopyProperties(copy),
                        Actions = CanWrite
                            ?
                            [
                                copy.IsActive
                                    ? Action("deactivate-substance-copy", $"{CopiesHref}/{copy.Id:D}/deactivate", "POST")
                                    : Action("reactivate-substance-copy", $"{CopiesHref}/{copy.Id:D}/reactivate", "POST")
                            ]
                            : null
                    })
            ]
        };

    private SirenEntity TypeCollection(bool includeArchived) =>
        new()
        {
            Class = ["substance-type-collection"],
            Properties = Json(new { title = "Types", description = "Types", includesArchived = includeArchived, maximumNameLength = 64, roles = Roles }),
            Entities =
            [
                .. Types.Where(type => includeArchived || !type.IsArchived).OrderBy(type => type.Name, StringComparer.OrdinalIgnoreCase)
                    .Select(type => new SirenSubEntity { Rel = ["item"], Href = $"{TypesHref}/{type.Id:D}", Properties = TypeProperties(type) })
            ],
            Links =
            [
                new SirenLink { Rel = ["self"], Href = TypesHref },
                new SirenLink { Rel = [SirenRelations.WithArchived], Href = $"{TypesHref}?includeArchived=true" }
            ],
            Actions = CanWrite ? [Action("create-substance-type", TypesHref, "POST")] : null
        };

    private SirenEntity TypeEntity(FakeSubstanceType type)
    {
        var href = $"{TypesHref}/{type.Id:D}";
        return new SirenEntity
        {
            Class = ["substance-type"],
            Properties = TypeProperties(type),
            Links = [new SirenLink { Rel = ["self"], Href = href }],
            Actions = CanWrite
                ?
                [
                    Action("rename-substance-type", href, "PUT"),
                    Action(type.IsArchived ? "unarchive-substance-type" : "archive-substance-type",
                        $"{href}/{(type.IsArchived ? "unarchive" : "archive")}", "POST")
                ]
                : null
        };
    }

    private SirenEntity RarityCollection(bool includeArchived) =>
        new()
        {
            Class = ["rarity-collection"],
            Entities =
            [
                .. Rarities.Where(rarity => includeArchived || !rarity.IsArchived).Select(rarity => new SirenSubEntity
                {
                    Rel = ["item"],
                    Href = $"{RaritiesHref}/{rarity.Id:D}",
                    Properties = Json(new
                    {
                        rarityId = rarity.Id,
                        name = rarity.Name,
                        position = Rarities.IndexOf(rarity),
                        isArchived = rarity.IsArchived,
                        version = rarity.Version
                    })
                })
            ],
            Links =
            [
                new SirenLink { Rel = ["self"], Href = RaritiesHref },
                new SirenLink { Rel = [SirenRelations.WithArchived], Href = $"{RaritiesHref}?includeArchived=true" }
            ]
        };

    private static JsonElement TypeProperties(FakeSubstanceType type) =>
        Json(new { substanceTypeId = type.Id, name = type.Name, role = type.Role, isArchived = type.IsArchived, version = type.Version });

    private JsonElement SubstanceProperties(FakeSubstance substance) =>
        Json(new
        {
            substanceId = substance.Id,
            name = substance.Name,
            substanceTypeId = substance.SubstanceTypeId,
            role = RoleOf(substance),
            rarityId = substance.RarityId,
            description = substance.Description,
            effect = substance.Effect,
            cost = substance.Cost,
            recipeLevel = substance.RecipeLevel,
            expiresOn = substance.ExpiresOn,
            useMode = substance.UseMode,
            efficacy = substance.Efficacy,
            imageId = substance.ImageId,
            ingredients = substance.Ingredients.Select(IngredientProperties).ToArray(),
            isArchived = substance.IsArchived,
            version = substance.Version
        });

    private JsonElement IngredientProperties((Guid SubstanceId, int Quantity) ingredient) =>
        Json(new
        {
            substanceId = ingredient.SubstanceId,
            name = Substances.SingleOrDefault(candidate => candidate.Id == ingredient.SubstanceId)?.Name ?? string.Empty,
            quantity = ingredient.Quantity,
            isArchived = Substances.SingleOrDefault(candidate => candidate.Id == ingredient.SubstanceId)?.IsArchived ?? false
        });

    private static JsonElement CopyProperties(FakeSubstanceCopy copy) =>
        Json(new
        {
            copyId = copy.Id,
            qrCode = copy.Id.ToString("N"),
            substanceId = copy.SubstanceId,
            printId = copy.PrintId,
            printedAtUtc = new DateTimeOffset(2026, 11, 30, 10, 0, 0, TimeSpan.Zero),
            printedBy = "operator",
            isActive = copy.IsActive,
            changedAtUtc = (DateTimeOffset?)null,
            changedBy = (string?)null
        });

    private static string SubstanceHref(FakeSubstance substance) => $"{SubstancesHref}/{substance.Id:D}";

    private static SirenAction Action(string name, string href, string method) =>
        new() { Name = name, Href = href, Method = method, Type = "application/json" };

    private static JsonElement Json(object value) => JsonSerializer.SerializeToElement(value, JsonOptions);
}
