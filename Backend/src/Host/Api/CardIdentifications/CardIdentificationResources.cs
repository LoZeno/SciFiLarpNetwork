using SciFiLarpNetwork.Backend.Application.CardIdentifications;
using SciFiLarpNetwork.Backend.Domain.CardIdentifications;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.CardIdentifications;

/// <summary>Builds the Siren representations of identifying one kind of card (WEBFORM-19, WEBFORM-20, SPEC-63).</summary>
internal sealed class CardIdentificationResources(IApplicationText text, string pathBase, IdentifiableCardKind cards)
{
    private const string JsonType = "application/json";

    private string ScreenPath => $"{pathBase}{cards.Route}";

    public string IdentificationPath(Guid identificationId) => $"{ScreenPath}/identifications/{identificationId:D}";

    public SirenEntity<CardIdentificationScreenProperties> Screen() =>
        new()
        {
            Class = [$"{cards.Name}-identification"],
            Properties = new CardIdentificationScreenProperties(),
            Links =
            [
                new SirenLink { Rel = ["self"], Href = ScreenPath },
                new SirenLink { Rel = [SirenRelations.CharacterSession], Href = $"{pathBase}/api/v1/device/character-session" }
            ],
            Actions =
            [
                new SirenAction
                {
                    Name = $"identify-{cards.Name}",
                    Href = $"{ScreenPath}/identifications",
                    Method = "POST",
                    Type = JsonType,
                    Title = text.GetLocalizedText(cards.TitleKey),
                    Fields =
                    [
                        new SirenField { Name = "requestId", Type = "hidden" },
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

    /// <summary>While the identification runs, nothing in it depends on the card or on what the character can identify.</summary>
    public SirenEntity<CardIdentificationProperties> Identification(CardIdentification identification) =>
        new()
        {
            Class = ["card-identification"],
            Properties = new CardIdentificationProperties(
                identification.IdentificationId, identification.StartedAtUtc, identification.SecondsLeft),
            Entities = identification.Card is { } card ? [Identified(card)] : null,
            Links =
            [
                new SirenLink { Rel = ["self"], Href = IdentificationPath(identification.IdentificationId) },
                new SirenLink { Rel = [cards.Relation], Href = ScreenPath }
            ],
            Actions = identification.Card is null
                ?
                [
                    new SirenAction
                    {
                        Name = "stop-identification",
                        Href = IdentificationPath(identification.IdentificationId),
                        Method = "DELETE",
                        Type = JsonType,
                        Title = text.GetLocalizedText("cardIdentification.stop")
                    }
                ]
                : null
        };

    private SirenSubEntity Identified(IdentifiedCard card) =>
        card switch
        {
            { Item: { } item } => IdentifiedCardEntities.Of(item, SirenRelations.IdentifiedItem, pathBase),
            { Substance: { } substance } =>
                IdentifiedCardEntities.Of(substance, SirenRelations.IdentifiedSubstance, pathBase),
            _ => throw new InvalidOperationException("An identified card is of an item or a substance.")
        };
}
