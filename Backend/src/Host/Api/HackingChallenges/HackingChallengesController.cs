using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.HackingChallenges;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.HackingChallenges;

/// <summary>
/// The challenges of the signed-in character (CROSSCUT-03). The character and the session come from the character session
/// only, and no answer ever holds a character the player has to find.
/// </summary>
[ApiController]
[Route("api/v1/device/hacking-challenges")]
[Produces(SirenMediaTypes.Json)]
[AllowAnonymous]
[RequireCharacterSession]
[EnableRateLimiting(HackingChallengeRateLimit.PolicyName)]
public sealed class HackingChallengesController(IHackingChallengeService challenges, IApplicationText text) : ControllerBase
{
    internal const string Route = "/api/v1/device/hacking-challenges";

    private HackingChallengeResources Resources => new(text, Request.PathBase);

    private ChallengeActor Actor
    {
        get
        {
            var current = HttpContext.Features.GetRequiredFeature<CurrentCharacterSession>();
            return new ChallengeActor(current.Session.CharacterId, current.Session.SessionId, current.Session.NetworkId,
                current.Device.DeviceId);
        }
    }

    /// <summary>The challenge running in this session, if any, so a page that was loaded again can go on.</summary>
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<HackingChallengesProperties>>> GetRunning(CancellationToken cancellationToken) =>
        Ok(Resources.Challenges(await challenges.FindRunningAsync(Actor, cancellationToken)));

    /// <returns>201 with the challenge, or 204 when the target was not protected and is open now.</returns>
    [HttpPost]
    public async Task<ActionResult<SirenEntity<HackingChallengeProperties>>> Start(
        [FromBody] HackingChallengeStartRequest request, CancellationToken cancellationToken)
    {
        var answer = await challenges.StartAsync(Actor,
            new ChallengeStart(request.RequestId, request.Target, request.TargetId, request.PlugCode), cancellationToken);
        return answer switch
        {
            { Refusal: not null } => Refused(answer),
            { Challenge: { } challenge } =>
                Created(Resources.ChallengePath(challenge.ChallengeId), Resources.Challenge(challenge)),
            _ => NoContent()
        };
    }

    /// <summary>
    /// Closes the id of a start whose answer was lost, and says which challenge it had started, if any, so the client can
    /// go on with it or give up.
    /// </summary>
    [HttpPost("closed-requests")]
    public async Task<ActionResult<SirenEntity<ClosedHackingChallengeStartProperties>>> CloseStart(
        [FromBody] HackingChallengeStartCloseRequest request, CancellationToken cancellationToken)
    {
        var closure = await challenges.CloseStartAsync(Actor, request.RequestId, cancellationToken);
        return closure.Refusal is { } refusal
            ? Refused(new ChallengeAnswer(refusal))
            : Ok(Resources.ClosedStart(closure));
    }

    [HttpGet("{challengeId:guid}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<HackingChallengeProperties>>> GetChallenge(
        Guid challengeId, CancellationToken cancellationToken) =>
        ToResult(await challenges.GetAsync(Actor, challengeId, cancellationToken));

    /// <summary>Keys above the cap are not taken; the answer tells the number of the next key, from which to send again.</summary>
    [HttpPost("{challengeId:guid}/keys")]
    public async Task<ActionResult<SirenEntity<HackingChallengeProperties>>> SendKeys(
        Guid challengeId, [FromBody] HackingChallengeKeysRequest request, CancellationToken cancellationToken) =>
        ToResult(await challenges.PlayAsync(Actor, challengeId,
            new KeyGroup(request.FirstKey, request.Keys, request.NoneLeft), cancellationToken));

    [HttpPost("{challengeId:guid}/give-up")]
    public async Task<ActionResult<SirenEntity<HackingChallengeProperties>>> GiveUp(
        Guid challengeId, CancellationToken cancellationToken) =>
        ToResult(await challenges.GiveUpAsync(Actor, challengeId, cancellationToken));

    private ActionResult<SirenEntity<HackingChallengeProperties>> ToResult(ChallengeAnswer answer) =>
        answer.Challenge is { } challenge ? Ok(Resources.Challenge(challenge)) : Refused(answer);

    private ObjectResult Refused(ChallengeAnswer answer)
    {
        if (answer.RetryAfter is { } wait)
        {
            Response.Headers.RetryAfter = HackingChallengeErrors.Seconds(wait);
        }

        return DeviceErrorResults.Create(HttpContext, HackingChallengeErrors.ToApiException(answer));
    }
}
