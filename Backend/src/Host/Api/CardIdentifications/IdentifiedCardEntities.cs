using SciFiLarpNetwork.Backend.Domain.Items;
using SciFiLarpNetwork.Backend.Domain.Substances;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.CardIdentifications;

/// <summary>Builds the entity of an item or a substance as players may know it, from its card or from having made it.</summary>
internal static class IdentifiedCardEntities
{
    public static SirenSubEntity Of(IdentifiedItem item, string relation, string pathBase) =>
        new()
        {
            Rel = [relation],
            Class = ["identified-item"],
            Properties = SirenJson.ToElement(IdentifiedItemProperties.Of(item)),
            Links = ImageLinks(SirenRelations.ItemImage, $"{pathBase}/api/v1/device/item-images", item.ImageId)
        };

    public static SirenSubEntity Of(IdentifiedSubstance substance, string relation, string pathBase) =>
        new()
        {
            Rel = [relation],
            Class = ["identified-substance"],
            Properties = SirenJson.ToElement(IdentifiedSubstanceProperties.Of(substance)),
            Links = ImageLinks(SirenRelations.SubstanceImage, $"{pathBase}/api/v1/device/substance-images", substance.ImageId)
        };

    /// <returns>The picture for players, or no link without one.</returns>
    private static SirenLink[] ImageLinks(string relation, string imagesPath, Guid? imageId) =>
        imageId is { } id ? [new SirenLink { Rel = [relation], Href = $"{imagesPath}/{id:D}" }] : [];
}
