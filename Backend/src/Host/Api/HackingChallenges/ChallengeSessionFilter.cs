using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc.Filters;
using SciFiLarpNetwork.Backend.Api.Breaches;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.Devices;
using SciFiLarpNetwork.Backend.Application.HackingChallenges;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;

namespace SciFiLarpNetwork.Backend.Api.HackingChallenges;

internal sealed class ChallengeSessionFilter(
    HackingSessionCheck hackingSessions,
    IDeviceAccessService deviceAccess,
    ICharacterSessionService characterSessions) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var httpContext = context.HttpContext;
        if (HackingSessionCookie.Read(httpContext.Request) is not null)
        {
            var (current, refusal) = await hackingSessions.RunAsync(httpContext);
            if (current is { Session: var session, Device: var device })
            {
                httpContext.Features.Set(new ChallengeActor(session.CharacterId, session.SessionId, session.NetworkId,
                    device.DeviceId, session.BreachId));
                await next();
                return;
            }

            if (CharacterSessionCookie.Read(httpContext.Request) is null)
            {
                context.Result = DeviceErrorResults.Create(httpContext, refusal!);
                return;
            }
        }

        await new CharacterSessionFilter(deviceAccess, characterSessions).OnActionExecutionAsync(context, () =>
        {
            var current = httpContext.Features.GetRequiredFeature<CurrentCharacterSession>();
            httpContext.Features.Set(new ChallengeActor(current.Session.CharacterId, current.Session.SessionId,
                current.Session.NetworkId, current.Device.DeviceId));
            return next();
        });
    }
}
