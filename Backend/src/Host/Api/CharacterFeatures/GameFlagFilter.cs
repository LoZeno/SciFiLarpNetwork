using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc.Filters;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.Skills;

namespace SciFiLarpNetwork.Backend.Api.CharacterFeatures;

internal sealed class GameFlagFilter(ICharacterGameFlagService characterGameFlags, GameFlag requiredFlag) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var httpContext = context.HttpContext;
        var current = httpContext.Features.GetRequiredFeature<CurrentCharacterSession>();
        var gameFlags = await characterGameFlags.GetGameFlagsAsync(
            current.Session.CharacterId, httpContext.RequestAborted);
        if (!gameFlags.Contains(requiredFlag))
        {
            context.Result = DeviceErrorResults.Create(httpContext, CharacterFeatureErrors.SkillRequired());
            return;
        }

        await next();
    }
}
