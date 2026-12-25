using SciFiLarpNetwork.Backend.Api.CharacterFeatures;
using SciFiLarpNetwork.Backend.Application.Workbenches;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Workbenches;

/// <summary>Builds the Siren representation of a character's own workbench products (WEBFORM-23).</summary>
internal sealed class CharacterProductResources(IApplicationText text, string pathBase)
{
    public const string Route = "/api/v1/device/workbench-products";

    /// <summary>The home lists it while there is something to collect, also after the character lost its workbench.</summary>
    public static CharacterFeature Feature { get; } =
        new(SirenRelations.CharacterProducts, Route, "workbenches.myProducts", RequiresProductToCollect: true);

    public SirenEntity<CharacterProductCollectionProperties> Products(CharacterProductPage page, bool includeAll)
    {
        var links = new List<SirenLink>
        {
            Link("self", includeAll, page.PageNumber),
            new() { Rel = [SirenRelations.CharacterSession], Href = $"{pathBase}/api/v1/device/character-session" }
        };
        if (page.PageNumber > 1)
        {
            links.Add(Link(SirenRelations.Previous, includeAll, Math.Min(page.PageNumber - 1, page.PageCount)));
        }

        if (page.PageNumber < page.PageCount)
        {
            links.Add(Link(SirenRelations.Next, includeAll, page.PageNumber + 1));
        }

        return new SirenEntity<CharacterProductCollectionProperties>
        {
            Class = ["character-product-collection"],
            Properties = new CharacterProductCollectionProperties(includeAll, page.PageNumber, page.PageCount, page.TotalCount),
            Entities =
            [
                .. page.Products.Select(product => new SirenSubEntity
                {
                    Rel = ["item"],
                    Class = ["character-product"],
                    Properties = SirenJson.ToElement(product)
                })
            ],
            Links = links,
            Actions =
            [
                new SirenAction
                {
                    Name = "filter-products",
                    Href = $"{pathBase}{Route}",
                    Method = "GET",
                    Title = text.GetLocalizedText("workbenches.showAll"),
                    Fields =
                    [
                        new SirenField
                        {
                            Name = "all",
                            Type = "checkbox",
                            Title = text.GetLocalizedText("workbenches.showAll"),
                            Value = SirenJson.ToElement(includeAll)
                        }
                    ]
                }
            ]
        };
    }

    private SirenLink Link(string relation, bool includeAll, int page) =>
        new() { Rel = [relation], Href = $"{pathBase}{Route}?all={(includeAll ? "true" : "false")}&page={page}" };
}
