using Microsoft.AspNetCore.Mvc.Filters;
using SciFiLarpNetwork.Backend.Api.Devices;

namespace SciFiLarpNetwork.Backend.Api.Breaches;

internal sealed class HackingSessionFilter(HackingSessionCheck check) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var (current, refusal) = await check.RunAsync(context.HttpContext);
        if (current is null)
        {
            context.Result = DeviceErrorResults.Create(context.HttpContext, refusal!);
            return;
        }

        context.HttpContext.Features.Set(current);
        await next();
    }
}
