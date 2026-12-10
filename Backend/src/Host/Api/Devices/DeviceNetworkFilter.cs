using Microsoft.AspNetCore.Mvc.Filters;
using SciFiLarpNetwork.Backend.Application.Devices;

namespace SciFiLarpNetwork.Backend.Api.Devices;

internal sealed class DeviceNetworkFilter(IDeviceAccessService deviceAccess) : IAsyncActionFilter
{
    public const string NetworkIdRouteValue = "networkId";

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var httpContext = context.HttpContext;
        if (!Guid.TryParse(context.RouteData.Values[NetworkIdRouteValue]?.ToString(), out var networkId))
        {
            context.Result = DeviceErrorResults.Create(httpContext, DeviceErrors.NetworkNotAllowed());
            return;
        }

        var access = await deviceAccess.OpenNetworkAsync(DeviceCookie.Read(httpContext.Request), networkId,
            httpContext.RequestAborted);
        if (access.Status == DeviceNetworkStatus.DeviceNotRegistered)
        {
            DeviceCookie.Clear(httpContext);
            context.Result = DeviceErrorResults.Create(httpContext, DeviceErrors.NotRegistered());
            return;
        }

        DeviceCookie.Renew(httpContext);
        if (access.Status == DeviceNetworkStatus.NetworkNotAllowed)
        {
            context.Result = DeviceErrorResults.Create(httpContext, DeviceErrors.NetworkNotAllowed());
            return;
        }

        httpContext.Features.Set(access);
        await next();
    }
}
