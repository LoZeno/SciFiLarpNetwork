using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.Workbenches;
using SciFiLarpNetwork.Backend.Domain.StartLimits;
using SciFiLarpNetwork.Backend.Domain.Workbenches;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Workbenches;

/// <summary>
/// Makes products from scanned cards, for characters with access to the workbench in the address (WEBFORM-23). The
/// character comes from the character session only, and the result is sent only after the wait.
/// </summary>
[ApiController]
[Route($"api/v1/device/workbenches/{{{WorkbenchRoute.Parameter}}}")]
[Produces(SirenMediaTypes.Json)]
[AllowAnonymous]
[RequireCharacterSession]
[RequireWorkbenchAccess]
public sealed class WorkbenchesController(IWorkbenchService workbenches, IApplicationText text) : ControllerBase
{
    /// <summary>The access filter already refused an unknown workbench.</summary>
    private WorkbenchRoute Bench => WorkbenchRoute.Find(RouteData.Values[WorkbenchRoute.Parameter] as string)!;

    private Workbench Workbench => Bench.Definition.Workbench;

    private WorkbenchResources Resources => new(text, Request.PathBase, Bench);

    private CharacterSession Character => HttpContext.Features.GetRequiredFeature<CurrentCharacterSession>().Session;

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<WorkbenchScreenProperties>>> GetScreen(CancellationToken cancellationToken) =>
        Ok(Resources.Screen(await workbenches.FailureUsesUpCardsAsync(Workbench, cancellationToken)));

    /// <summary>Tells what a scanned or typed card is, before it goes on the bench. The code travels in the body only.</summary>
    [HttpPost("cards")]
    public async Task<ActionResult<SirenEntity<WorkbenchCard>>> ReadCard(
        [FromBody] WorkbenchCardRequest request,
        CancellationToken cancellationToken)
    {
        var answer = await workbenches.ReadCardAsync(Workbench, request.Code, request.BenchCardIds ?? [], cancellationToken);
        return answer.Card is { } card ? Ok(Resources.Card(card)) : Refused(WorkbenchErrors.ToApiException(answer.Outcome));
    }

    [HttpPost("attempts")]
    public async Task<ActionResult<SirenEntity<WorkbenchAttemptProperties>>> Start(
        [FromBody] WorkbenchStartRequest request,
        CancellationToken cancellationToken)
    {
        var answer = await workbenches.StartAsync(
            Character.CharacterId, Workbench, request.RequestId, request.CardIds, request.SawFailureWarning, cancellationToken);
        if (answer.RetryAfter is { } retryAfter)
        {
            await RecordGuessingAsync(retryAfter, cancellationToken);
        }

        return answer.Attempt is { } attempt
            ? Created(Resources.AttemptPath(attempt.AttemptId), Resources.Attempt(attempt))
            : Refused(WorkbenchErrors.ToApiException(answer));
    }

    /// <summary>
    /// Completes the attempt once its wait is over. It is a POST because it uses up the cards; sending it again returns
    /// the same outcome.
    /// </summary>
    [HttpPost("attempts/{attemptId:guid}/result")]
    public async Task<ActionResult<SirenEntity<WorkbenchAttemptProperties>>> Finish(
        Guid attemptId,
        CancellationToken cancellationToken)
    {
        var answer = await workbenches.FinishAsync(Character.CharacterId, Workbench, attemptId, cancellationToken);
        return answer.Attempt is { } attempt
            ? Ok(Resources.Attempt(attempt))
            : Refused(WorkbenchErrors.ToApiException(answer));
    }

    /// <summary>The player left the bench. It succeeds when nothing runs, so sending it again is safe.</summary>
    [HttpDelete("attempts/{attemptId:guid}")]
    public async Task<IActionResult> Cancel(Guid attemptId, CancellationToken cancellationToken)
    {
        await workbenches.CancelAsync(Character.CharacterId, Workbench, attemptId, cancellationToken);
        return NoContent();
    }

    /// <summary>
    /// Closes the id of a start whose answer was lost, and says which attempt it had started, if any, so the client can
    /// cancel it.
    /// </summary>
    [HttpPost("closed-requests")]
    public async Task<ActionResult<SirenEntity<ClosedWorkbenchStartProperties>>> CloseStart(
        [FromBody] WorkbenchStartCloseRequest request,
        CancellationToken cancellationToken)
    {
        var closure = await workbenches.CloseStartAsync(Character.CharacterId, Workbench, request.RequestId, cancellationToken);
        return closure.Outcome == WorkbenchAnswerOutcome.Succeeded
            ? Ok(Resources.ClosedStart(closure.AttemptId))
            : Refused(WorkbenchErrors.ToApiException(closure.Outcome));
    }

    /// <summary>Names the character in the warning, so game masters can tell who is guessing recipes.</summary>
    private ValueTask RecordGuessingAsync(TimeSpan retryAfter, CancellationToken cancellationToken)
    {
        var character = Character;
        var source =
            $"character \"{character.Name}\" ({character.CharacterId}) at {RateLimitRejections.ClientAddress(HttpContext)}";
        return RateLimitRejections.RecordAsync(HttpContext, CharacterStartLimit.Window, retryAfter,
            "workbench attempt", character.CharacterId.ToString("D"), _ => Task.FromResult(source), cancellationToken);
    }

    private ObjectResult Refused(ApiException error) => DeviceErrorResults.Create(HttpContext, error);
}
