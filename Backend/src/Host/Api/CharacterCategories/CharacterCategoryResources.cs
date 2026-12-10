using SciFiLarpNetwork.Backend.Application.CharacterCategories;
using SciFiLarpNetwork.Backend.Domain.CharacterCategories;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.CharacterCategories;

/// <summary>
/// Builds the Siren representations of the species and character-type lists. Write actions are advertised only when
/// <paramref name="canWrite"/> is set; the server still authorizes every request.
/// </summary>
internal sealed class CharacterCategoryResources(IApplicationText text, string pathBase, bool canWrite)
{
    private const string JsonType = "application/json";

    public static string Segment(CharacterCategoryList list) =>
        list == CharacterCategoryList.Species ? "species" : "character-types";

    public static CharacterCategoryList? ListOf(string segment) =>
        segment switch
        {
            "species" => CharacterCategoryList.Species,
            "character-types" => CharacterCategoryList.CharacterType,
            _ => null
        };

    public string CollectionPath(CharacterCategoryList list) => $"{pathBase}/api/v1/{Segment(list)}";

    public string EntryPath(CharacterCategoryList list, Guid entryId) => $"{CollectionPath(list)}/{entryId:D}";

    public SirenEntity<CharacterCategoryCollectionProperties> Collection(
        CharacterCategoryList list,
        IReadOnlyList<CharacterCategorySummary> entries,
        bool includeArchived)
    {
        var path = CollectionPath(list);
        var other = list == CharacterCategoryList.Species ? CharacterCategoryList.CharacterType : CharacterCategoryList.Species;
        return new SirenEntity<CharacterCategoryCollectionProperties>
        {
            Class = [$"{Segment(list)}-collection"],
            Properties = new CharacterCategoryCollectionProperties(
                list,
                text.GetLocalizedText(TitleKey(list)),
                text.GetLocalizedText($"{TitleKey(list)}Description"),
                includeArchived),
            Entities = entries.Select(entry => new SirenSubEntity
            {
                Rel = ["item"],
                Class = [ClassOf(list)],
                Href = EntryPath(list, entry.EntryId),
                Properties = SirenJson.ToElement(entry)
            }).ToArray(),
            Links =
            [
                new SirenLink { Rel = ["self"], Href = includeArchived ? $"{path}?includeArchived=true" : path },
                new SirenLink { Rel = [SirenRelations.WithArchived], Href = $"{path}?includeArchived=true" },
                new SirenLink { Rel = [SirenRelations.WithoutArchived], Href = path },
                new SirenLink { Rel = [RelationOf(other)], Href = CollectionPath(other), Title = text.GetLocalizedText(TitleKey(other)) },
                new SirenLink { Rel = [SirenRelations.Talents], Href = $"{pathBase}/api/v1/talents", Title = text.GetLocalizedText("api.talents") },
                new SirenLink { Rel = [SirenRelations.Skills], Href = $"{pathBase}/api/v1/skills", Title = text.GetLocalizedText("api.skills") }
            ],
            Actions = canWrite
                ?
                [
                    new SirenAction
                    {
                        Name = $"create-{ClassOf(list)}",
                        Href = path,
                        Method = "POST",
                        Type = JsonType,
                        Title = text.GetLocalizedText($"api.create{Capitalized(list)}"),
                        Fields = Fields(list, null)
                    }
                ]
                : null
        };
    }

    public SirenEntity<CharacterCategorySummary> Entry(CharacterCategorySummary entry)
    {
        var path = EntryPath(entry.List, entry.EntryId);
        return new SirenEntity<CharacterCategorySummary>
        {
            Class = [ClassOf(entry.List)],
            Properties = entry,
            Links =
            [
                new SirenLink { Rel = ["self"], Href = path },
                new SirenLink { Rel = ["collection"], Href = CollectionPath(entry.List) }
            ],
            Actions = canWrite
                ?
                [
                    new SirenAction
                    {
                        Name = $"update-{ClassOf(entry.List)}",
                        Href = path,
                        Method = "PUT",
                        Type = JsonType,
                        Title = text.GetLocalizedText($"api.update{Capitalized(entry.List)}"),
                        Fields =
                        [
                            new SirenField
                            {
                                Name = "version",
                                Type = "hidden",
                                Value = SirenJson.ToElement(entry.Version),
                                Title = text.GetLocalizedText("skills.version")
                            },
                            .. Fields(entry.List, entry)
                        ]
                    },
                    new SirenAction
                    {
                        Name = entry.IsArchived ? $"unarchive-{ClassOf(entry.List)}" : $"archive-{ClassOf(entry.List)}",
                        Href = entry.IsArchived ? $"{path}/unarchive" : $"{path}/archive",
                        Method = "POST",
                        Type = JsonType,
                        Title = text.GetLocalizedText(entry.IsArchived
                            ? $"api.unarchive{Capitalized(entry.List)}"
                            : $"api.archive{Capitalized(entry.List)}")
                    }
                ]
                : null
        };
    }

    private static string ClassOf(CharacterCategoryList list) =>
        list == CharacterCategoryList.Species ? "species" : "character-type";

    private static string Capitalized(CharacterCategoryList list) =>
        list == CharacterCategoryList.Species ? "Species" : "CharacterType";

    private static string TitleKey(CharacterCategoryList list) =>
        list == CharacterCategoryList.Species ? "api.species" : "api.characterTypes";

    private static string RelationOf(CharacterCategoryList list) =>
        list == CharacterCategoryList.Species ? SirenRelations.Species : SirenRelations.CharacterTypes;

    /// <summary>The name, then the fields of the list: baseline skills for a species, the talent limit and baseline
    /// talent for a character type.</summary>
    private SirenField[] Fields(CharacterCategoryList list, CharacterCategorySummary? entry) =>
        list == CharacterCategoryList.Species
            ?
            [
                Field("name", "text", "characterCategories.name", entry?.Name),
                Field("baselineSkills", "hidden", "characterCategories.baselineSkills",
                    entry?.BaselineSkills.Select(skill => new BaselineSkill(skill.SkillId, skill.Count)).ToArray() ?? [])
            ]
            :
            [
                Field("name", "text", "characterCategories.name", entry?.Name),
                Field("talentLimit", "number", "characterCategories.talentLimit", entry?.TalentLimit),
                Field("baselineTalentId", "text", "characterCategories.baselineTalent", entry?.BaselineTalentId)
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
