using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.About;

/// <summary>The product name, version, copyright and licence of this server, for anyone (WEBFORM-37).</summary>
[ApiController]
[Route("api/v1/about")]
[Produces(SirenMediaTypes.Json)]
public sealed class AboutController(IApplicationText text) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet]
    [ProducesResponseType(typeof(SirenEntity<AboutProperties>), StatusCodes.Status200OK)]
    public ActionResult<SirenEntity<AboutProperties>> GetAbout()
    {
        var product = ProductInformation.Server;
        return Ok(new SirenEntity<AboutProperties>
        {
            Class = ["about"],
            Properties = new AboutProperties(product.ProductName, product.Version, product.Copyright, product.License),
            Links =
            [
                new SirenLink { Rel = ["self"], Href = ApiPath("/api/v1/about") },
                new SirenLink { Rel = ["up"], Href = ApiPath("/api/v1") },
                new SirenLink
                {
                    Rel = [SirenRelations.SourceCode],
                    Href = product.RepositoryUrl,
                    Title = text.GetLocalizedText("api.sourceCode")
                },
                new SirenLink
                {
                    Rel = [SirenRelations.Help],
                    Href = $"{product.RepositoryUrl}/wiki",
                    Title = text.GetLocalizedText("api.userGuide")
                },
                new SirenLink
                {
                    Rel = [SirenRelations.License],
                    Href = $"{product.RepositoryUrl}/blob/master/LICENSE",
                    Title = text.GetLocalizedText("api.licenceText")
                }
            ]
        });
    }

    private string ApiPath(string path) => $"{Request.PathBase}{path}";
}
