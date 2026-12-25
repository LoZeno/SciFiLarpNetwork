using SciFiLarpNetwork.Backend.Api.CharacterFeatures;
using SciFiLarpNetwork.Backend.Api.ScannedCards;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.SubstanceIdentification;

/// <summary>Builds the Siren representations of identifying substances (WEBFORM-20, WEBFORM-21).</summary>
internal sealed class SubstanceIdentificationResources(IApplicationText text, string pathBase)
{
    private const string Route = "/api/v1/device/substance-identification";

    public static CharacterFeature Feature { get; } =
        new(SirenRelations.SubstanceIdentification, Route, "substanceIdentification.identifySubstance",
            [GameFlag.GivesChemicalIdentification, GameFlag.GivesToxinIdentification]);

    private string Path => $"{pathBase}{Route}";

    public SirenEntity<SubstanceIdentificationProperties> Identification() =>
        CardIdentificationEntities.Create("substance", new SubstanceIdentificationProperties(), Path, pathBase,
            "substanceIdentification.identifySubstance", text);

    /// <summary>An identification is not kept, so it has no address of its own.</summary>
    public SirenEntity<IdentifiedSubstanceProperties> Identified(IdentifiedSubstance substance) =>
        new()
        {
            Class = ["identified-substance"],
            Properties = new IdentifiedSubstanceProperties(substance.Name, substance.TypeName, substance.Role,
                substance.Description, substance.Effect, substance.UseMode, substance.Efficacy, substance.ExpiresOn,
                substance.IsUsedUp),
            Links =
            [
                new SirenLink { Rel = [SirenRelations.SubstanceIdentification], Href = Path },
                .. ImageLinks(substance.ImageId)
            ]
        };

    private IEnumerable<SirenLink> ImageLinks(Guid? imageId) =>
        imageId is { } id
            ?
            [
                new SirenLink
                {
                    Rel = [SirenRelations.SubstanceImage],
                    Href = $"{pathBase}/api/v1/device/substance-images/{id:D}"
                }
            ]
            : [];
}
