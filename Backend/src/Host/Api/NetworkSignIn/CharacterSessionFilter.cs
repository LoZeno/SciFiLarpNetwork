using Microsoft.AspNetCore.Mvc.Filters;
using SciFiLarpNetwork.Backend.Api.Devices;

namespace SciFiLarpNetwork.Backend.Api.NetworkSignIn;

internal sealed class CharacterSessionFilter(CharacterSessionCheck check) : IAsyncActionFilter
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
