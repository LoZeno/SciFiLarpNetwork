using SciFiLarpNetwork.Backend.Api.CharacterFeatures;
using SciFiLarpNetwork.Backend.Api.ScannedCards;
using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.ItemIdentification;

/// <summary>Builds the Siren representations of identifying items (WEBFORM-19).</summary>
internal sealed class ItemIdentificationResources(IApplicationText text, string pathBase)
{
    private const string Route = "/api/v1/device/item-identification";

    public static CharacterFeature Feature { get; } =
        new(SirenRelations.ItemIdentification, Route, "itemIdentification.identifyItem");

    private string Path => $"{pathBase}{Route}";

    public SirenEntity<ItemIdentificationProperties> Identification() =>
        CardIdentificationEntities.Create("item", new ItemIdentificationProperties(), Path, pathBase,
            "itemIdentification.identifyItem", text);

    /// <summary>An identification is not kept, so it has no address of its own.</summary>
    public SirenEntity<IdentifiedItemProperties> Identified(IdentifiedItem item) =>
        new()
        {
            Class = ["identified-item"],
            Properties = new IdentifiedItemProperties(item.Name, item.TypeName, item.Description, item.Effect,
                item.Charges, item.ExpiresOn, item.IsUsedUp),
            Links =
            [
                new SirenLink { Rel = [SirenRelations.ItemIdentification], Href = Path },
                .. ImageLinks(item.ImageId)
            ]
        };

    private IEnumerable<SirenLink> ImageLinks(Guid? imageId) =>
        imageId is { } id
            ? [new SirenLink { Rel = [SirenRelations.ItemImage], Href = $"{pathBase}/api/v1/device/item-images/{id:D}" }]
            : [];
}
