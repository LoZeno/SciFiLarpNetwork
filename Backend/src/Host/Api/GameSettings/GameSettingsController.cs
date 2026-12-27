using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Application.Administration;
using SciFiLarpNetwork.Backend.Application.GameSettings;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.GameSettings;

/// <summary>
/// Shows and saves the game settings (SPEC-55), one section at a time. Readers can see every value; only
/// administrators save. Players never reach these endpoints.
/// </summary>
[ApiController]
[Route("api/v1/game-settings")]
[Produces(SirenMediaTypes.Json)]
public sealed class GameSettingsController(
    IGameSettingsService<WaitTimes> waitTimes,
    IGameSettingsService<FailureUsesUpInputs> failureUsesUpInputs,
    IGameSettingsService<OpenToEveryone> openToEveryone,
    IApplicationText text) : ControllerBase
{
    private const string WaitTimesPath = "wait-times";
    private const string WaitTimesTitle = "gameSettings.waitTimes";
    private const string FailureUsesUpInputsPath = "failure-uses-up-inputs";
    private const string FailureUsesUpInputsTitle = "gameSettings.failureUsesUpInputs";
    private const string OpenToEveryonePath = "open-to-everyone";
    private const string OpenToEveryoneTitle = "gameSettings.openToEveryone";

    private GameSettingsResources Resources =>
        new(text, Request.PathBase, User.IsInRole(AdministratorRoles.Administrator));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet]
    public ActionResult<SirenEntity<GameSettingsProperties>> GetGameSettings() =>
        Ok(Resources.Root(
        [
            Resources.Item(WaitTimesPath, WaitTimesTitle),
            Resources.Item(FailureUsesUpInputsPath, FailureUsesUpInputsTitle),
            Resources.Item(OpenToEveryonePath, OpenToEveryoneTitle),
            Resources.Item(HackingSettingsController.SectionPath, HackingSettingsController.SectionTitle)
        ]));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet(WaitTimesPath)]
    public async Task<ActionResult<SirenEntity<GameSettingsSectionProperties<WaitTimes>>>> GetWaitTimes(
        CancellationToken cancellationToken) =>
        WaitTimesSection(await waitTimes.GetAsync(cancellationToken));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPut(WaitTimesPath)]
    public async Task<ActionResult<SirenEntity<GameSettingsSectionProperties<WaitTimes>>>> SaveWaitTimes(
        [FromBody] WaitTimesSaveRequest request,
        CancellationToken cancellationToken) =>
        WaitTimesSection(GameSettingsErrors.Unwrap(
            await waitTimes.SaveAsync(request.Version, request.ToValues(), cancellationToken)));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet(FailureUsesUpInputsPath)]
    public async Task<ActionResult<SirenEntity<GameSettingsSectionProperties<FailureUsesUpInputs>>>> GetFailureUsesUpInputs(
        CancellationToken cancellationToken) =>
        FailureUsesUpInputsSection(await failureUsesUpInputs.GetAsync(cancellationToken));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPut(FailureUsesUpInputsPath)]
    public async Task<ActionResult<SirenEntity<GameSettingsSectionProperties<FailureUsesUpInputs>>>> SaveFailureUsesUpInputs(
        [FromBody] FailureUsesUpInputsSaveRequest request,
        CancellationToken cancellationToken) =>
        FailureUsesUpInputsSection(GameSettingsErrors.Unwrap(
            await failureUsesUpInputs.SaveAsync(request.Version, request.ToValues(), cancellationToken)));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet(OpenToEveryonePath)]
    public async Task<ActionResult<SirenEntity<GameSettingsSectionProperties<OpenToEveryone>>>> GetOpenToEveryone(
        CancellationToken cancellationToken) =>
        OpenToEveryoneSection(await openToEveryone.GetAsync(cancellationToken));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPut(OpenToEveryonePath)]
    public async Task<ActionResult<SirenEntity<GameSettingsSectionProperties<OpenToEveryone>>>> SaveOpenToEveryone(
        [FromBody] OpenToEveryoneSaveRequest request,
        CancellationToken cancellationToken) =>
        OpenToEveryoneSection(GameSettingsErrors.Unwrap(
            await openToEveryone.SaveAsync(request.Version, request.ToValues(), cancellationToken)));

    private OkObjectResult WaitTimesSection(GameSettingsSection<WaitTimes> section) =>
        Ok(Resources.Section(WaitTimesPath, WaitTimesTitle, section, WaitTimes.Default));

    private OkObjectResult FailureUsesUpInputsSection(GameSettingsSection<FailureUsesUpInputs> section) =>
        Ok(Resources.Section(FailureUsesUpInputsPath, FailureUsesUpInputsTitle, section, FailureUsesUpInputs.Default));

    private OkObjectResult OpenToEveryoneSection(GameSettingsSection<OpenToEveryone> section) =>
        Ok(Resources.Section(OpenToEveryonePath, OpenToEveryoneTitle, section, OpenToEveryone.Default));
}
