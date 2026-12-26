using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.Items;
using SciFiLarpNetwork.Backend.Domain.Networks;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Domain.Substances;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Substances;

/// <summary>
/// Builds the Siren representations of substance types, substances and copies. Write actions are advertised only when
/// <paramref name="canWrite"/> is set; the server still authorizes every request. Recipe actions are advertised only
/// for roles that have a recipe.
/// </summary>
internal sealed class SubstanceResources(IApplicationText text, string pathBase, bool canWrite)
{
    private const string JsonType = "application/json";

    public string SubstanceTypesPath => $"{pathBase}/api/v1/substance-types";

    public string SubstancesPath => $"{pathBase}/api/v1/substances";

    public string RaritiesPath => $"{pathBase}/api/v1/rarities";

    public string SubstanceCardsPath => $"{pathBase}/api/v1/substance-cards";

    public string SubstanceTypePath(Guid substanceTypeId) => $"{SubstanceTypesPath}/{substanceTypeId:D}";

    public string SubstancePath(Guid substanceId) => $"{SubstancesPath}/{substanceId:D}";

    public string SubstanceCopiesPath(Guid substanceId) => $"{SubstancePath(substanceId)}/copies";

    public string CopyPath(Guid copyId) => $"{pathBase}/api/v1/substance-copies/{copyId:D}";

    public string ImagePath(Guid imageId) => $"{pathBase}/api/v1/substance-images/{imageId:D}";

    public SirenEntity<SubstanceTypeCollectionProperties> SubstanceTypeCollection(
        IReadOnlyList<SubstanceTypeSummary> types, bool includeArchived) =>
        new()
        {
            Class = ["substance-type-collection"],
            Properties = new SubstanceTypeCollectionProperties(
                text.GetLocalizedText("api.substanceTypes"),
                text.GetLocalizedText("api.substanceTypesDescription"),
                includeArchived,
                CatalogNames.MaximumLength,
                Enum.GetValues<SubstanceRole>()),
            Entities = [.. types.Select(type => ListItem("substance-type", SubstanceTypePath(type.SubstanceTypeId), type))],
            Links =
            [
                Self(includeArchived ? $"{SubstanceTypesPath}?includeArchived=true" : SubstanceTypesPath),
                new SirenLink { Rel = [SirenRelations.WithArchived], Href = $"{SubstanceTypesPath}?includeArchived=true" },
                new SirenLink { Rel = [SirenRelations.WithoutArchived], Href = SubstanceTypesPath },
                SubstancesLink()
            ],
            Actions = canWrite
                ?
                [
                    new SirenAction
                    {
                        Name = "create-substance-type",
                        Href = SubstanceTypesPath,
                        Method = "POST",
                        Type = JsonType,
                        Title = text.GetLocalizedText("api.createSubstanceType"),
                        Fields =
                        [
                            Field("name", "text", "substances.name", (string?)null),
                            Field("role", "text", "substances.role", (SubstanceRole?)null)
                        ]
                    }
                ]
                : null
        };

    public SirenEntity<SubstanceTypeSummary> SubstanceType(SubstanceTypeSummary type)
    {
        var path = SubstanceTypePath(type.SubstanceTypeId);
        return new SirenEntity<SubstanceTypeSummary>
        {
            Class = ["substance-type"],
            Properties = type,
            Links = [Self(path), Collection(SubstanceTypesPath)],
            Actions = canWrite
                ?
                [
                    new SirenAction
                    {
                        Name = "rename-substance-type",
                        Href = path,
                        Method = "PUT",
                        Type = JsonType,
                        Title = text.GetLocalizedText("api.renameSubstanceType"),
                        Fields = [VersionField(type.Version), Field("name", "text", "substances.name", type.Name)]
                    },
                    type.IsArchived
                        ? PostAction("unarchive-substance-type", $"{path}/unarchive", "api.unarchiveSubstanceType")
                        : PostAction("archive-substance-type", $"{path}/archive", "api.archiveSubstanceType")
                ]
                : null
        };
    }

    public SirenEntity<SubstanceCollectionProperties> SubstanceCollection(SubstancePage page, SubstanceQuery query) =>
        new()
        {
            Class = ["substance-collection"],
            Properties = new SubstanceCollectionProperties(
                text.GetLocalizedText("api.substances"),
                text.GetLocalizedText("api.substancesDescription"),
                TrimmedSearch(query),
                query.SubstanceTypeId,
                query.IncludeArchived,
                page.PageNumber,
                page.PageCount,
                page.TotalCount,
                CatalogNames.MaximumLength,
                ItemTexts.MaximumTextLength,
                ItemTexts.MaximumCost,
                SubstanceTexts.MaximumEfficacy,
                SubstanceRecipes.MaximumQuantity,
                SubstanceRecipes.MaximumIngredients,
                RecipeLevels.Maximum,
                ISubstancePrintService.MaxCopiesPerSubstance,
                ISubstancePrintService.MaxCards,
                NetworkImageFormats.MaximumByteCount,
                Enum.GetValues<SubstanceUseMode>()),
            Entities = [.. page.Substances.Select(substance => ListItem("substance", SubstancePath(substance.SubstanceId), substance))],
            Links =
            [
                .. PageLinks(page, query),
                new SirenLink
                {
                    Rel = [SirenRelations.SubstanceTypes],
                    Href = SubstanceTypesPath,
                    Title = text.GetLocalizedText("api.substanceTypes")
                },
                new SirenLink { Rel = [SirenRelations.Rarities], Href = RaritiesPath, Title = text.GetLocalizedText("api.rarities") }
            ],
            Actions =
            [
                new SirenAction
                {
                    Name = "search-substances",
                    Href = SubstancesPath,
                    Method = "GET",
                    Title = text.GetLocalizedText("api.searchSubstances"),
                    Fields =
                    [
                        Field("search", "search", "substances.search", TrimmedSearch(query)),
                        Field("substanceTypeId", "text", "substances.type", query.SubstanceTypeId),
                        Field("includeArchived", "checkbox", "substances.includeArchived", query.IncludeArchived),
                        Field("role", "text", "substances.role", query.Role)
                    ]
                },
                CardAction("preview-substance-cards", "preview", "api.previewSubstanceCards",
                [
                    Field("substanceIds", "hidden", "substances.substances", Array.Empty<Guid>()),
                    Field("copiesPerSubstance", "number", "substances.copiesPerSubstance", 1)
                ]),
                .. canWrite
                    ? (SirenAction[])
                    [
                        new SirenAction
                        {
                            Name = "create-substance",
                            Href = SubstancesPath,
                            Method = "POST",
                            Type = JsonType,
                            Title = text.GetLocalizedText("api.createSubstance"),
                            Fields =
                            [
                                .. SubstanceFields(null),
                                Field("ingredients", "list", "substances.recipe", Array.Empty<object>()),
                                Field("clonedFromSubstanceId", "hidden", "substances.clonedFrom", (Guid?)null)
                            ]
                        },
                        CardAction("print-substance-cards", "print", "api.printSubstanceCards",
                        [
                            Field("printId", "hidden", "substances.printId", (Guid?)null),
                            Field("substanceIds", "hidden", "substances.substances", Array.Empty<Guid>()),
                            Field("copiesPerSubstance", "number", "substances.copiesPerSubstance", 1)
                        ]),
                        CardAction("reprint-substance-cards", "reprint", "api.reprintSubstanceCards",
                            [Field("copyIds", "hidden", "substances.copies", Array.Empty<Guid>())]),
                        CardAction("reprint-substance-print", "reprint-print", "api.reprintSubstancePrint",
                            [Field("printId", "hidden", "substances.printId", (Guid?)null)])
                    ]
                    : []
            ]
        };

    public SirenEntity<SubstanceSummary> Substance(SubstanceSummary substance)
    {
        var path = SubstancePath(substance.SubstanceId);
        return new SirenEntity<SubstanceSummary>
        {
            Class = ["substance"],
            Properties = substance,
            Entities = [.. substance.Ingredients.Select(ingredient => IngredientEntity(substance, ingredient))],
            Links =
            [
                Self(path),
                Collection(SubstancesPath),
                new SirenLink
                {
                    Rel = [SirenRelations.SubstanceCopies],
                    Href = SubstanceCopiesPath(substance.SubstanceId),
                    Title = text.GetLocalizedText("api.substanceCopies")
                },
                .. substance.ImageId is { } imageId
                    ? [new SirenLink { Rel = [SirenRelations.SubstanceImage], Href = ImagePath(imageId) }]
                    : Array.Empty<SirenLink>()
            ],
            Actions = canWrite ? SubstanceActions(substance) : null
        };
    }

    public SirenEntity<SubstanceCopyCollectionProperties> CopyCollection(Guid substanceId, IReadOnlyList<SubstanceCopySummary> copies) =>
        new()
        {
            Class = ["substance-copy-collection"],
            Properties = new SubstanceCopyCollectionProperties(text.GetLocalizedText("api.substanceCopies"), substanceId, copies.Count),
            Entities = [.. copies.Select(CopyEntity)],
            Links = [Self(SubstanceCopiesPath(substanceId)), new SirenLink { Rel = ["up"], Href = SubstancePath(substanceId) }]
        };

    public SirenEntity<SubstanceCopySummary> Copy(SubstanceCopySummary copy) =>
        new()
        {
            Class = ["substance-copy"],
            Properties = copy,
            Links = [Self(CopyPath(copy.CopyId)), new SirenLink { Rel = ["up"], Href = SubstanceCopiesPath(copy.SubstanceId) }],
            Actions = canWrite ? [CopyAction(copy)] : null
        };

    private SirenLink SubstancesLink() =>
        new() { Rel = [SirenRelations.Substances], Href = SubstancesPath, Title = text.GetLocalizedText("api.substances") };

    private SirenSubEntity CopyEntity(SubstanceCopySummary copy) =>
        new()
        {
            Rel = ["item"],
            Class = ["substance-copy"],
            Href = CopyPath(copy.CopyId),
            Properties = SirenJson.ToElement(copy),
            Actions = canWrite ? [CopyAction(copy)] : null
        };

    private SirenAction CopyAction(SubstanceCopySummary copy) =>
        copy.IsActive
            ? PostAction("deactivate-substance-copy", $"{CopyPath(copy.CopyId)}/deactivate", "api.deactivateSubstanceCopy")
            : PostAction("reactivate-substance-copy", $"{CopyPath(copy.CopyId)}/reactivate", "api.reactivateSubstanceCopy");

    private SirenAction[] SubstanceActions(SubstanceSummary substance)
    {
        var path = SubstancePath(substance.SubstanceId);
        List<SirenAction> actions =
        [
            new()
            {
                Name = "update-substance",
                Href = path,
                Method = "PUT",
                Type = JsonType,
                Title = text.GetLocalizedText("api.updateSubstance"),
                Fields = [VersionField(substance.Version), .. SubstanceFields(substance)]
            },
            substance.IsArchived
                ? PostAction("unarchive-substance", $"{path}/unarchive", "api.unarchiveSubstance")
                : PostAction("archive-substance", $"{path}/archive", "api.archiveSubstance"),
            new()
            {
                Name = "set-substance-image",
                Href = $"{path}/image",
                Method = "PUT",
                Type = JsonType,
                Title = text.GetLocalizedText("api.setSubstanceImage"),
                Fields = [VersionField(substance.Version), Field("content", "file", "substances.image", (string?)null)]
            }
        ];
        if (SubstanceRecipes.HasRecipe(substance.Role))
        {
            actions.Add(new SirenAction
            {
                Name = "add-substance-ingredient",
                Href = $"{path}/ingredients",
                Method = "POST",
                Type = JsonType,
                Title = text.GetLocalizedText("api.addSubstanceIngredient"),
                Fields =
                [
                    VersionField(substance.Version),
                    Field("substanceId", "text", "substances.ingredient", (Guid?)null),
                    Field("quantity", "number", "substances.quantity", 1)
                ]
            });
        }

        if (substance.ImageId is not null)
        {
            actions.Add(new SirenAction
            {
                Name = "remove-substance-image",
                Href = $"{path}/image",
                Method = "DELETE",
                Type = JsonType,
                Title = text.GetLocalizedText("api.removeSubstanceImage"),
                Fields = [VersionField(substance.Version)]
            });
        }

        return [.. actions];
    }

    private SirenSubEntity IngredientEntity(SubstanceSummary substance, SubstanceIngredientSummary ingredient)
    {
        var path = $"{SubstancePath(substance.SubstanceId)}/ingredients/{ingredient.SubstanceId:D}";
        return new SirenSubEntity
        {
            Rel = [SirenRelations.Ingredient],
            Class = ["substance-ingredient"],
            Href = SubstancePath(ingredient.SubstanceId),
            Properties = SirenJson.ToElement(ingredient),
            Actions = canWrite
                ?
                [
                    new SirenAction
                    {
                        Name = "change-ingredient-quantity",
                        Href = path,
                        Method = "PUT",
                        Type = JsonType,
                        Title = text.GetLocalizedText("api.changeIngredientQuantity"),
                        Fields = [VersionField(substance.Version), Field("quantity", "number", "substances.quantity", ingredient.Quantity)]
                    },
                    new SirenAction
                    {
                        Name = "remove-substance-ingredient",
                        Href = path,
                        Method = "DELETE",
                        Type = JsonType,
                        Title = text.GetLocalizedText("api.removeSubstanceIngredient"),
                        Fields = [VersionField(substance.Version)]
                    }
                ]
                : null
        };
    }

    private SirenLink[] PageLinks(SubstancePage page, SubstanceQuery query)
    {
        var links = new List<SirenLink>
        {
            Self(PageHref(query with { PageNumber = page.PageNumber })),
            new() { Rel = [SirenRelations.First], Href = PageHref(query with { PageNumber = 1 }) },
            new() { Rel = [SirenRelations.Last], Href = PageHref(query with { PageNumber = page.PageCount }) },
            new() { Rel = [SirenRelations.WithArchived], Href = PageHref(query with { IncludeArchived = true, PageNumber = 1 }) },
            new() { Rel = [SirenRelations.WithoutArchived], Href = PageHref(query with { IncludeArchived = false, PageNumber = 1 }) }
        };
        if (page.PageNumber > 1)
        {
            links.Add(new SirenLink
            {
                Rel = [SirenRelations.Previous],
                Href = PageHref(query with { PageNumber = page.PageNumber - 1 })
            });
        }

        if (page.PageNumber < page.PageCount)
        {
            links.Add(new SirenLink { Rel = [SirenRelations.Next], Href = PageHref(query with { PageNumber = page.PageNumber + 1 }) });
        }

        return [.. links];
    }

    private string PageHref(SubstanceQuery query)
    {
        var parameters = new List<string>();
        if (TrimmedSearch(query) is { } search)
        {
            parameters.Add($"search={Uri.EscapeDataString(search)}");
        }

        if (query.SubstanceTypeId is { } substanceTypeId)
        {
            parameters.Add($"substanceTypeId={substanceTypeId:D}");
        }

        if (query.IncludeArchived)
        {
            parameters.Add("includeArchived=true");
        }

        if (query.Role is { } role)
        {
            parameters.Add($"role={SirenJson.ToElement(role).GetString()}");
        }

        if (query.PageNumber > 1)
        {
            parameters.Add($"page={query.PageNumber}");
        }

        return parameters.Count == 0 ? SubstancesPath : $"{SubstancesPath}?{string.Join('&', parameters)}";
    }

    private static string? TrimmedSearch(SubstanceQuery query) =>
        string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim();

    private static SirenSubEntity ListItem<T>(string itemClass, string href, T properties) =>
        new() { Rel = ["item"], Class = [itemClass], Href = href, Properties = SirenJson.ToElement(properties) };

    private static SirenLink Self(string href) => new() { Rel = ["self"], Href = href };

    private static SirenLink Collection(string href) => new() { Rel = ["collection"], Href = href };

    private SirenAction PostAction(string name, string href, string titleKey) =>
        new() { Name = name, Href = href, Method = "POST", Type = JsonType, Title = text.GetLocalizedText(titleKey) };

    private SirenAction CardAction(string name, string pathSuffix, string titleKey, SirenField[] fields) =>
        new()
        {
            Name = name,
            Href = $"{SubstanceCardsPath}/{pathSuffix}",
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText(titleKey),
            Fields = fields
        };

    private SirenField VersionField(long version) =>
        new()
        {
            Name = "version",
            Type = "hidden",
            Value = SirenJson.ToElement(version),
            Title = text.GetLocalizedText("substances.version")
        };

    private SirenField[] SubstanceFields(SubstanceSummary? substance) =>
    [
        Field("name", "text", "substances.name", substance?.Name),
        Field("substanceTypeId", "text", "substances.type", substance?.SubstanceTypeId),
        Field("rarityId", "text", "substances.rarity", substance?.RarityId),
        Field("description", "textarea", "substances.description", substance?.Description),
        Field("effect", "textarea", "substances.effect", substance?.Effect),
        Field("cost", "number", "substances.cost", substance?.Cost),
        Field("expiresOn", "date", "substances.expiresOn", substance?.ExpiresOn),
        Field("useMode", "text", "substances.useMode", substance?.UseMode),
        Field("efficacy", "number", "substances.efficacy", substance?.Efficacy),
        Field("recipeLevel", "number", "substances.recipeLevel", substance?.RecipeLevel ?? 0)
    ];

    private SirenField Field<T>(string name, string type, string titleKey, T? value) =>
        new()
        {
            Name = name,
            Type = type,
            Title = text.GetLocalizedText(titleKey),
            Value = value is null ? null : SirenJson.ToElement(value)
        };
}
