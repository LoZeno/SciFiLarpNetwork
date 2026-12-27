using SciFiLarpNetwork.Backend.Application.CardTemplates;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.CardTemplates;

/// <summary>
/// Builds the Siren representations of card templates. Readers get the source link; upload, preview, and reset are
/// advertised only when <paramref name="canWrite"/> is set, and reset only while an uploaded template is in use.
/// The server still authorizes and validates every request.
/// </summary>
internal sealed class CardTemplateResources(IApplicationText text, string pathBase, bool canWrite)
{
    public const string CharacterKind = CardTemplateKeys.Character;
    public const string ItemKind = CardTemplateKeys.Item;
    public const string IngredientKind = CardTemplateKeys.Ingredient;
    public const string SubstanceKind = CardTemplateKeys.Substance;
    public const string DatapadKind = CardTemplateKeys.Datapad;
    public const string AccessKind = CardTemplateKeys.Access;
    public const string PlugKind = CardTemplateKeys.Plug;
    private const string JsonType = "application/json";

    public string CollectionPath => $"{pathBase}/api/v1/card-templates";

    /// <param name="templates">Each card kind with its template state, in the order the screen lists them.</param>
    public SirenEntity<CardTemplateCollectionProperties> Collection(
        IReadOnlyList<(string Kind, CardTemplateSummary Summary)> templates) =>
        new()
        {
            Class = ["card-template-collection"],
            Properties = new CardTemplateCollectionProperties(
                text.GetLocalizedText("api.cardTemplates"),
                text.GetLocalizedText("api.cardTemplatesDescription")),
            Entities =
            [
                .. templates.Select(template => new SirenSubEntity
                {
                    Rel = ["item"],
                    Class = ["card-template"],
                    Href = KindPath(template.Kind),
                    Properties = SirenJson.ToElement(Properties(template.Kind, template.Summary))
                })
            ],
            Links = [new SirenLink { Rel = ["self"], Href = CollectionPath }]
        };

    public SirenEntity<CardTemplateProperties> Template(string kind, CardTemplateSummary summary)
    {
        var path = KindPath(kind);
        return new SirenEntity<CardTemplateProperties>
        {
            Class = ["card-template"],
            Properties = Properties(kind, summary),
            Links =
            [
                new SirenLink { Rel = ["self"], Href = path },
                new SirenLink { Rel = ["collection"], Href = CollectionPath },
                new SirenLink
                {
                    Rel = [SirenRelations.TemplateSource],
                    Href = $"{path}/source",
                    Type = CardTemplatesController.TemplateMediaType,
                    Title = text.GetLocalizedText("api.downloadCardTemplate")
                }
            ],
            Actions = canWrite ? Actions(path, summary) : null
        };
    }

    private string KindPath(string kind) => $"{CollectionPath}/{kind}";

    private CardTemplateProperties Properties(string kind, CardTemplateSummary summary) =>
        new(kind, text.GetLocalizedText($"cardTemplates.{kind}"), summary.IsDefault, summary.UploadedBy,
            summary.UploadedAtUtc, summary.Version);

    private SirenAction[] Actions(string path, CardTemplateSummary summary)
    {
        var actions = new List<SirenAction>
        {
            new()
            {
                Name = "upload-card-template",
                Href = path,
                Method = "PUT",
                Type = JsonType,
                Title = text.GetLocalizedText("api.uploadCardTemplate"),
                Fields = [VersionField(summary.Version), ContentField()]
            },
            new()
            {
                Name = "preview-card-template",
                Href = $"{path}/preview",
                Method = "POST",
                Type = JsonType,
                Title = text.GetLocalizedText("api.previewCardTemplate"),
                Fields = [ContentField()]
            }
        };

        if (!summary.IsDefault)
        {
            actions.Add(new SirenAction
            {
                Name = "reset-card-template",
                Href = $"{path}/reset",
                Method = "POST",
                Type = JsonType,
                Title = text.GetLocalizedText("api.resetCardTemplate"),
                Fields = [VersionField(summary.Version)]
            });
        }

        return [.. actions];
    }

    private SirenField VersionField(long version) =>
        new() { Name = "version", Type = "hidden", Value = SirenJson.ToElement(version), Title = text.GetLocalizedText("skills.version") };

    private SirenField ContentField() =>
        new() { Name = "content", Type = "file", Title = text.GetLocalizedText("cardTemplates.file") };
}
