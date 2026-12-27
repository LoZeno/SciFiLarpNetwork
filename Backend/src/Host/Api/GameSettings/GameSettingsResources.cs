using System.Text.Json;
using SciFiLarpNetwork.Backend.Application.GameSettings;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.GameSettings;

/// <summary>
/// Builds the Siren representations of the game settings. Saving is advertised only when <paramref name="canWrite"/>
/// is set; the server still authorizes and validates every request.
/// </summary>
internal sealed class GameSettingsResources(IApplicationText text, string pathBase, bool canWrite)
{
    private const string SectionClass = "game-settings-section";

    private string RootPath => $"{pathBase}/api/v1/game-settings";

    public SirenEntity<GameSettingsProperties> Root(IReadOnlyList<SirenSubEntity> sections) =>
        new()
        {
            Class = ["game-settings"],
            Properties = new GameSettingsProperties(
                text.GetLocalizedText("api.gameSettings"),
                text.GetLocalizedText("api.gameSettingsDescription")),
            Entities = sections,
            Links = [new SirenLink { Rel = ["self"], Href = RootPath }]
        };

    /// <param name="section">The last part of the section's address.</param>
    public SirenSubEntity Item(string section, string titleKey) =>
        new()
        {
            Rel = ["item"],
            Class = [SectionClass, section],
            Href = SectionPath(section),
            Title = text.GetLocalizedText(titleKey)
        };

    public SirenEntity<GameSettingsSectionProperties<TValues>> Section<TValues>(
        string section,
        string titleKey,
        GameSettingsSection<TValues> current,
        TValues defaults) =>
        new()
        {
            Class = [SectionClass, section],
            Properties = new GameSettingsSectionProperties<TValues>(
                text.GetLocalizedText(titleKey), text.GetLocalizedText($"{titleKey}Hint"), current.Version, current.Values,
                defaults),
            Links =
            [
                new SirenLink { Rel = ["self"], Href = SectionPath(section) },
                new SirenLink { Rel = ["collection"], Href = RootPath }
            ],
            Actions = canWrite ? [SaveAction(section, current)] : null
        };

    /// <summary>The Hacking section, with its limits, and with the preview for readers and administrators.</summary>
    public SirenEntity<GameSettingsSectionProperties<HackingSettings>> HackingSection(
        string section,
        string titleKey,
        GameSettingsSection<HackingSettings> current)
    {
        var entity = Section(section, titleKey, current, HackingSettings.Default);
        return entity with
        {
            Properties = entity.Properties! with { Limits = HackingSettings.Limits },
            Actions = [.. entity.Actions ?? [], PreviewAction(section, current.Values)]
        };
    }

    public SirenEntity<HackingPreviewProperties> HackingPreview(string section, IReadOnlyList<HackingPreviewRow> rows) =>
        new()
        {
            Class = ["hacking-preview"],
            Properties = new HackingPreviewProperties(rows),
            Links = [new SirenLink { Rel = ["up"], Href = SectionPath(section) }]
        };

    private string SectionPath(string section) => $"{RootPath}/{section}";

    private SirenAction SaveAction<TValues>(string section, GameSettingsSection<TValues> current) =>
        new()
        {
            Name = "save-game-settings",
            Href = SectionPath(section),
            Method = "PUT",
            Type = "application/json",
            Title = text.GetLocalizedText("api.saveGameSettings"),
            Fields =
            [
                new SirenField
                {
                    Name = "version",
                    Type = "hidden",
                    Value = SirenJson.ToElement(current.Version),
                    Title = text.GetLocalizedText("skills.version")
                },
                .. SettingFields(current.Values)
            ]
        };

    private SirenAction PreviewAction(string section, HackingSettings current) =>
        new()
        {
            Name = "preview-hacking-settings",
            Href = $"{SectionPath(section)}/preview",
            Method = "POST",
            Type = "application/json",
            Title = text.GetLocalizedText("api.previewHackingSettings"),
            Fields = [.. SettingFields(current)]
        };

    private IEnumerable<SirenField> SettingFields<TValues>(TValues values) =>
        SirenJson.ToElement(values).EnumerateObject().Select(SettingField);

    private SirenField SettingField(JsonProperty setting) =>
        new()
        {
            Name = setting.Name,
            Type = setting.Value.ValueKind == JsonValueKind.Number ? "number" : "checkbox",
            Value = setting.Value.Clone(),
            Title = text.GetLocalizedText($"gameSettings.{setting.Name}")
        };
}
