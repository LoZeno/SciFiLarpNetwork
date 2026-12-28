using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Application.Administration;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Discovery;

[ApiController]
[Route("api")]
[Produces(SirenMediaTypes.Json)]
public sealed class ApiRootController(IApplicationText text) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet]
    [ProducesResponseType(typeof(SirenEntity<ApiRootProperties>), StatusCodes.Status200OK)]
    public ActionResult<SirenEntity<ApiRootProperties>> GetRoot()
    {
        var apiRoot = ApiPath("/api");

        return Ok(new SirenEntity<ApiRootProperties>
        {
            Class = ["api"],
            Properties = new ApiRootProperties(text.GetLocalizedText("app.name")),
            Links =
            [
                new SirenLink { Rel = ["self"], Href = apiRoot },
                new SirenLink
                {
                    Rel = [SirenRelations.LatestVersion],
                    Href = ApiPath("/api/v1"),
                    Title = text.GetLocalizedText("api.latestVersion")
                },
                new SirenLink
                {
                    Rel = ["service-desc"],
                    Href = ApiPath("/openapi/v1.json"),
                    Type = "application/json",
                    Title = text.GetLocalizedText("api.serviceDescription")
                }
            ]
        });
    }

    [AllowAnonymous]
    [HttpGet("v1")]
    [ProducesResponseType(typeof(SirenEntity<ApiVersionProperties>), StatusCodes.Status200OK)]
    public ActionResult<SirenEntity<ApiVersionProperties>> GetVersionOne()
    {
        var versionPath = ApiPath("/api/v1");
        Response.Headers.CacheControl = "no-store";
        var links = new List<SirenLink>
        {
            new() { Rel = ["self"], Href = versionPath },
            new() { Rel = ["up"], Href = ApiPath("/api") },
            new()
            {
                Rel = ["service-desc"],
                Href = ApiPath("/openapi/v1.json"),
                Type = "application/json",
                Title = text.GetLocalizedText("api.serviceDescription")
            }
        };
        links.Add(new SirenLink
        {
            Rel = [SirenRelations.Device],
            Href = ApiPath("/api/v1/device"),
            Title = text.GetLocalizedText("api.device")
        });
        links.Add(new SirenLink
        {
            Rel = [SirenRelations.DeviceRegistration],
            Href = ApiPath("/api/v1/device/registration"),
            Title = text.GetLocalizedText("api.deviceRegistration")
        });
        links.Add(new SirenLink
        {
            Rel = [SirenRelations.About],
            Href = ApiPath("/api/v1/about"),
            Title = text.GetLocalizedText("api.about")
        });

        if (User.IsInRole(AdministratorRoles.Reader) || User.IsInRole(AdministratorRoles.Administrator))
        {
            links.Add(new SirenLink
            {
                Rel = [SirenRelations.Navigation, SirenRelations.AdministratorAccounts],
                Href = ApiPath("/api/v1/admin/accounts"),
                Title = text.GetLocalizedText("api.administratorAccounts")
            });
            links.Add(new SirenLink
            {
                Rel = [SirenRelations.Navigation, SirenRelations.Players],
                Href = ApiPath("/api/v1/players"),
                Title = text.GetLocalizedText("api.playersAndCharacters")
            });
            links.Add(new SirenLink
            {
                Rel = [SirenRelations.Navigation, SirenRelations.Talents],
                Href = ApiPath("/api/v1/talents"),
                Title = text.GetLocalizedText("api.talents")
            });
            links.Add(new SirenLink
            {
                Rel = [SirenRelations.Navigation, SirenRelations.Species],
                Href = ApiPath("/api/v1/species"),
                Title = text.GetLocalizedText("api.speciesAndCharacterTypes")
            });
            links.Add(new SirenLink
            {
                Rel = [SirenRelations.Navigation, SirenRelations.CharacterStats],
                Href = ApiPath("/api/v1/character-stats"),
                Title = text.GetLocalizedText("api.characterStats")
            });
            links.Add(new SirenLink
            {
                Rel = [SirenRelations.Navigation, SirenRelations.Networks],
                Href = ApiPath("/api/v1/networks"),
                Title = text.GetLocalizedText("api.networks")
            });
            links.Add(new SirenLink
            {
                Rel = [SirenRelations.Navigation, SirenRelations.Devices],
                Href = ApiPath("/api/v1/devices"),
                Title = text.GetLocalizedText("api.devices")
            });
            links.Add(new SirenLink
            {
                Rel = [SirenRelations.Navigation, SirenRelations.Events],
                Href = ApiPath("/api/v1/events"),
                Title = text.GetLocalizedText("api.events")
            });
            links.Add(new SirenLink
            {
                Rel = [SirenRelations.Navigation, SirenRelations.EventPrints],
                Href = ApiPath("/api/v1/events"),
                Title = text.GetLocalizedText("api.eventPrints")
            });
            links.Add(new SirenLink
            {
                Rel = [SirenRelations.Navigation, SirenRelations.Messages],
                Href = ApiPath("/api/v1/messages"),
                Title = text.GetLocalizedText("api.messages")
            });
            links.Add(new SirenLink
            {
                Rel = [SirenRelations.Navigation, SirenRelations.PersonalFiles],
                Href = ApiPath("/api/v1/characters"),
                Title = text.GetLocalizedText("api.personalFiles")
            });
            links.Add(new SirenLink
            {
                Rel = [SirenRelations.Navigation, SirenRelations.News],
                Href = ApiPath("/api/v1/news"),
                Title = text.GetLocalizedText("api.news")
            });
            links.Add(new SirenLink
            {
                Rel = [SirenRelations.Navigation, SirenRelations.Items],
                Href = ApiPath("/api/v1/items"),
                Title = text.GetLocalizedText("api.items")
            });
            links.Add(new SirenLink
            {
                Rel = [SirenRelations.Navigation, SirenRelations.Substances],
                Href = ApiPath("/api/v1/substances"),
                Title = text.GetLocalizedText("api.substances")
            });
            links.Add(new SirenLink
            {
                Rel = [SirenRelations.Navigation, SirenRelations.WorkbenchProducts],
                Href = ApiPath("/api/v1/workbench-products"),
                Title = text.GetLocalizedText("api.workbenchProducts")
            });
            links.Add(new SirenLink
            {
                Rel = [SirenRelations.Navigation, SirenRelations.Datapads],
                Href = ApiPath("/api/v1/datapads"),
                Title = text.GetLocalizedText("api.datapads")
            });
            links.Add(new SirenLink
            {
                Rel = [SirenRelations.Navigation, SirenRelations.Conditions],
                Href = ApiPath("/api/v1/conditions"),
                Title = text.GetLocalizedText("api.conditions")
            });
            links.Add(new SirenLink
            {
                Rel = [SirenRelations.Navigation, SirenRelations.HackingPlugs],
                Href = ApiPath("/api/v1/hacking-plugs"),
                Title = text.GetLocalizedText("api.hackingPlugs")
            });
            links.Add(new SirenLink
            {
                Rel = [SirenRelations.Navigation, SirenRelations.HackingLog],
                Href = ApiPath("/api/v1/hacking-log"),
                Title = text.GetLocalizedText("api.hackingLog")
            });
            links.Add(new SirenLink
            {
                Rel = [SirenRelations.Navigation, SirenRelations.CardTemplates],
                Href = ApiPath("/api/v1/card-templates"),
                Title = text.GetLocalizedText("api.cardTemplates")
            });
            links.Add(new SirenLink
            {
                Rel = [SirenRelations.Navigation, SirenRelations.GameSettings],
                Href = ApiPath("/api/v1/game-settings"),
                Title = text.GetLocalizedText("api.gameSettings")
            });
        }

        return Ok(new SirenEntity<ApiVersionProperties>
        {
            Class = ["api", "version"],
            Properties = new ApiVersionProperties("v1", text.GetLocalizedText("app.name")),
            Links = links,
            Actions = User.Identity?.IsAuthenticated == true
                ? null
                :
                [
                    new SirenAction
                    {
                        Name = "administrator-sign-in",
                        Href = ApiPath("/api/v1/admin/session"),
                        Method = "POST",
                        Type = "application/json",
                        Title = text.GetLocalizedText("management.signIn"),
                        Fields =
                        [
                            new SirenField { Name = "userName", Title = text.GetLocalizedText("management.userName") },
                            new SirenField { Name = "password", Type = "password", Title = text.GetLocalizedText("management.password") }
                        ]
                    }
                ]
        });
    }

    private string ApiPath(string path) => $"{Request.PathBase}{path}";
}
