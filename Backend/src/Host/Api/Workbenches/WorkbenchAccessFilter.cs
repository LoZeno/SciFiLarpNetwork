using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc.Filters;
using SciFiLarpNetwork.Backend.Api.CharacterFeatures;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.Players;

namespace SciFiLarpNetwork.Backend.Api.Workbenches;

internal sealed class WorkbenchAccessFilter(ICharacterGameFlagService characterGameFlags) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var httpContext = context.HttpContext;
        if (WorkbenchRoute.Find(context.RouteData.Values[WorkbenchRoute.Parameter] as string) is not { } route)
        {
            context.Result = DeviceErrorResults.Create(httpContext,
                new ApiException(StatusCodes.Status404NotFound, ApiErrorCodes.NotFound, ApiErrorCodes.NotFound));
            return;
        }

        var characterId = httpContext.Features.GetRequiredFeature<CurrentCharacterSession>().Session.CharacterId;
        var gameFlags = await characterGameFlags.GetGameFlagsAsync(characterId, httpContext.RequestAborted);
        if (!gameFlags.Contains(route.Definition.AccessFlag))
        {
            context.Result = DeviceErrorResults.Create(httpContext, CharacterFeatureErrors.SkillRequired());
            return;
        }

        await next();
    }
}
