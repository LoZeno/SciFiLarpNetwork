using Microsoft.AspNetCore.Mvc.Filters;
using SciFiLarpNetwork.Backend.Api.Breaches;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Application.HackingChallenges;

namespace SciFiLarpNetwork.Backend.Api.HackingChallenges;

internal sealed class ChallengeSessionFilter(
    HackingSessionCheck hackingSessionCheck,
    CharacterSessionCheck characterSessionCheck,
    IHackingSessionService hackingSessions) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var (actor, refusal) = await FindActorAsync(context.HttpContext);
        if (actor is null)
        {
            context.Result = DeviceErrorResults.Create(context.HttpContext, refusal!);
            return;
        }

        context.HttpContext.Features.Set(actor);
        await next();
    }

    private async Task<(ChallengeActor? Actor, ApiException? Refusal)> FindActorAsync(HttpContext httpContext)
    {
        if (HackingSessionCookie.Read(httpContext.Request) is not null)
        {
            var (hacker, refusal) = await hackingSessionCheck.RunAtHackingAccessAsync(httpContext);
            if (hacker is { Session: var session, Device: var device })
            {
                return (new ChallengeActor(session.CharacterId, session.SessionId, session.NetworkId, device.DeviceId,
                    session.BreachId), null);
            }

            if (CharacterSessionCookie.Read(httpContext.Request) is null)
            {
                return (null, refusal);
            }
        }

        var (signedIn, characterRefusal) = await characterSessionCheck.RunAsync(httpContext);
        return signedIn is null ? (null, characterRefusal) : (await ActorOfAsync(), null);

        // Challenges are also played on other pages, so they do not keep the page of a remote breach in contact.
        async Task<ChallengeActor> ActorOfAsync() =>
            new(signedIn.Session.CharacterId, signedIn.Session.SessionId, signedIn.Session.NetworkId, signedIn.Device.DeviceId)
            {
                SignedInNetworkId = signedIn.Session.NetworkId,
                Remote = (await hackingSessions.FindRemoteAsync(signedIn.Session.SessionId, isContact: false,
                    httpContext.RequestAborted))?.Session
            };
    }
}
