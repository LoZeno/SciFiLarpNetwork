using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Application.Administration;
using SciFiLarpNetwork.Backend.Application.GameSettings;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.GameSettings;

/// <summary>
/// The Hacking section of the game settings (SPEC-26), which adds a preview of values that are not saved yet. Players
/// never reach these endpoints.
/// </summary>
[ApiController]
[Route("api/v1/game-settings/" + SectionPath)]
[Produces(SirenMediaTypes.Json)]
public sealed class HackingSettingsController(IGameSettingsService<HackingSettings> hackingSettings, IApplicationText text)
    : ControllerBase
{
    internal const string SectionPath = "hacking";
    internal const string SectionTitle = "gameSettings.hacking";

    private GameSettingsResources Resources =>
        new(text, Request.PathBase, User.IsInRole(AdministratorRoles.Administrator));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet]
    public async Task<ActionResult<SirenEntity<GameSettingsSectionProperties<HackingSettings>>>> GetHackingSettings(
        CancellationToken cancellationToken) =>
        Section(await hackingSettings.GetAsync(cancellationToken));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPut]
    public async Task<ActionResult<SirenEntity<GameSettingsSectionProperties<HackingSettings>>>> SaveHackingSettings(
        [FromBody] HackingSettingsSaveRequest request,
        CancellationToken cancellationToken) =>
        Section(GameSettingsErrors.Unwrap(
            await hackingSettings.SaveAsync(request.Version, request.ToValues(), cancellationToken)));

    /// <summary>Works out what the values give and saves nothing, so readers may use it too.</summary>
    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpPost("preview")]
    public ActionResult<SirenEntity<HackingPreviewProperties>> PreviewHackingSettings([FromBody] HackingPreviewRequest request)
    {
        var values = request.ToValues();
        var check = HackingSettingsCheck.Of(values);
        return check == GameSettingsOutcome.Succeeded
            ? Ok(Resources.HackingPreview(SectionPath, HackingPreview.Of(values)))
            : throw GameSettingsErrors.ToApiException(check);
    }

    private OkObjectResult Section(GameSettingsSection<HackingSettings> section) =>
        Ok(Resources.HackingSection(SectionPath, SectionTitle, section));
}
