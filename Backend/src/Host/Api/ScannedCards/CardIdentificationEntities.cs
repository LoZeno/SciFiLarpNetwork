using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.ScannedCards;

/// <summary>Builds what every kind of card identification offers a character (WEBFORM-19, WEBFORM-20).</summary>
internal static class CardIdentificationEntities
{
    /// <param name="kind">The kind of card in the class and the action name, for example <c>item</c>.</param>
    /// <param name="path">The address of the identification, with the path base.</param>
    /// <param name="titleKey">The localization key of the action's title.</param>
    public static SirenEntity<TProperties> Create<TProperties>(string kind, TProperties properties, string path,
        string pathBase, string titleKey, IApplicationText text) =>
        new()
        {
            Class = [$"{kind}-identification"],
            Properties = properties,
            Links =
            [
                new SirenLink { Rel = ["self"], Href = path },
                new SirenLink { Rel = [SirenRelations.CharacterSession], Href = $"{pathBase}/api/v1/device/character-session" }
            ],
            Actions =
            [
                new SirenAction
                {
                    Name = $"identify-{kind}",
                    Href = $"{path}/identifications",
                    Method = "POST",
                    Type = "application/json",
                    Title = text.GetLocalizedText(titleKey),
                    Fields =
                    [
                        new SirenField
                        {
                            Name = "code",
                            Type = "text",
                            Title = text.GetLocalizedText("cardIdentification.code")
                        }
                    ]
                }
            ]
        };
}
