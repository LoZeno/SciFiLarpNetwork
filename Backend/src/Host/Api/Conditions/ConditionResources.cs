using SciFiLarpNetwork.Backend.Application.Conditions;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Conditions;

/// <summary>
/// Builds the Siren representations of the condition catalog and of a character's conditions. Write actions are
/// advertised only when <paramref name="canWrite"/> is set; the server still authorizes every request.
/// </summary>
internal sealed class ConditionResources(IApplicationText text, string pathBase, bool canWrite)
{
    private const string JsonType = "application/json";

    public string ConditionsPath => $"{pathBase}/api/v1/conditions";

    public string ConditionPath(Guid conditionId) => $"{ConditionsPath}/{conditionId:D}";

    public string CharacterConditionsPath(Guid characterId) => $"{CharacterPath(characterId)}/conditions";

    private string CharactersPath => $"{pathBase}/api/v1/characters";

    private string CharacterPath(Guid characterId) => $"{CharactersPath}/{characterId:D}";

    public SirenEntity<ConditionCollectionProperties> ConditionCollection(
        IReadOnlyList<ConditionSummary> conditions,
        bool includeArchived) =>
        new()
        {
            Class = ["condition-collection"],
            Properties = new ConditionCollectionProperties(
                text.GetLocalizedText("api.conditions"),
                text.GetLocalizedText("api.conditionsDescription"),
                includeArchived),
            Entities = conditions.Select(condition => new SirenSubEntity
            {
                Rel = ["item"],
                Class = ["condition"],
                Href = ConditionPath(condition.ConditionId),
                Properties = SirenJson.ToElement(condition)
            }).ToArray(),
            Links =
            [
                new SirenLink { Rel = ["self"], Href = WithArchived(ConditionsPath, includeArchived) },
                new SirenLink { Rel = [SirenRelations.WithArchived], Href = WithArchived(ConditionsPath, includeArchived: true) },
                new SirenLink { Rel = [SirenRelations.WithoutArchived], Href = ConditionsPath },
                new SirenLink { Rel = [SirenRelations.Characters], Href = CharactersPath, Title = text.GetLocalizedText("api.characters") }
            ],
            Actions = canWrite
                ?
                [
                    new SirenAction
                    {
                        Name = "create-condition",
                        Href = ConditionsPath,
                        Method = "POST",
                        Type = JsonType,
                        Title = text.GetLocalizedText("api.createCondition"),
                        Fields = ConditionFields(null)
                    }
                ]
                : null
        };

    public SirenEntity<ConditionSummary> Condition(ConditionSummary condition) =>
        new()
        {
            Class = ["condition"],
            Properties = condition,
            Links =
            [
                new SirenLink { Rel = ["self"], Href = ConditionPath(condition.ConditionId) },
                new SirenLink { Rel = ["collection"], Href = ConditionsPath }
            ],
            Actions = canWrite
                ?
                [
                    new SirenAction
                    {
                        Name = "update-condition",
                        Href = ConditionPath(condition.ConditionId),
                        Method = "PUT",
                        Type = JsonType,
                        Title = text.GetLocalizedText("api.updateCondition"),
                        Fields = [VersionField(condition.Version), .. ConditionFields(condition)]
                    },
                    ArchiveAction(condition)
                ]
                : null
        };

    public SirenEntity<CharacterConditionsSummary> CharacterConditions(CharacterConditionsSummary conditions)
    {
        var path = CharacterConditionsPath(conditions.CharacterId);
        return new SirenEntity<CharacterConditionsSummary>
        {
            Class = ["character-conditions"],
            Properties = conditions,
            Links =
            [
                new SirenLink { Rel = ["self"], Href = path },
                new SirenLink { Rel = [SirenRelations.Character], Href = CharacterPath(conditions.CharacterId) },
                new SirenLink { Rel = [SirenRelations.Conditions], Href = ConditionsPath, Title = text.GetLocalizedText("api.conditions") }
            ],
            Actions = canWrite
                ?
                [
                    CharacterConditionAction("assign-condition", path, "api.assignCondition", conditions.Version),
                    CharacterConditionAction("remove-condition", $"{path}/remove", "api.removeCondition", conditions.Version)
                ]
                : null
        };
    }

    private SirenAction CharacterConditionAction(string name, string href, string titleKey, long version) =>
        new()
        {
            Name = name,
            Href = href,
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText(titleKey),
            Fields = [VersionField(version), Field("conditionId", "hidden", "conditions.condition", (Guid?)null)]
        };

    private SirenAction ArchiveAction(ConditionSummary condition) =>
        new()
        {
            Name = condition.IsArchived ? "unarchive-condition" : "archive-condition",
            Href = $"{ConditionPath(condition.ConditionId)}/{(condition.IsArchived ? "unarchive" : "archive")}",
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText(condition.IsArchived ? "api.unarchiveCondition" : "api.archiveCondition")
        };

    private static string WithArchived(string path, bool includeArchived) =>
        includeArchived ? $"{path}?includeArchived=true" : path;

    private SirenField VersionField(long version) =>
        new() { Name = "version", Type = "hidden", Value = SirenJson.ToElement(version), Title = text.GetLocalizedText("conditions.version") };

    private SirenField[] ConditionFields(ConditionSummary? condition) =>
    [
        Field("name", "text", "conditions.name", condition?.Name),
        Field("description", "textarea", "conditions.description", condition?.Description),
        Field("sampleCodes", "text", "conditions.sampleCodes", condition?.SampleCodes)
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
