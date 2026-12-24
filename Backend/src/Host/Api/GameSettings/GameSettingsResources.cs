using System.Text.Json;
using SciFiLarpNetwork.Backend.Application.GameSettings;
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
                .. SirenJson.ToElement(current.Values).EnumerateObject().Select(SettingField)
            ]
        };

    private SirenField SettingField(JsonProperty setting) =>
        new()
        {
            Name = setting.Name,
            Type = setting.Value.ValueKind == JsonValueKind.Number ? "number" : "checkbox",
            Value = setting.Value.Clone(),
            Title = text.GetLocalizedText($"gameSettings.{setting.Name}")
        };
}
