using Microsoft.AspNetCore.Mvc.Filters;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Application.Breaches;

namespace SciFiLarpNetwork.Backend.Api.Breaches;

internal sealed class BreachFilter(HackingSessionCheck check) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var (current, refusal) = await check.RunAsync(context.HttpContext);
        if (current?.Session.BreachId is not { } breachId)
        {
            context.Result = DeviceErrorResults.Create(context.HttpContext, refusal ?? BreachErrors.NotBreached());
            return;
        }

        context.HttpContext.Features.Set(current);
        context.HttpContext.Features.Set(
            new OpenBreach(breachId, current.Session.CharacterId, current.Session.NetworkId));
        await next();
    }
}
