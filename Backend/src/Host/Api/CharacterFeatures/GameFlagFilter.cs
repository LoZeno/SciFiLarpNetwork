using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc.Filters;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.Skills;

namespace SciFiLarpNetwork.Backend.Api.CharacterFeatures;

/// <param name="requiredFlags">The flags that open the action; any one of them is enough.</param>
internal sealed class GameFlagFilter(ICharacterGameFlagService characterGameFlags, GameFlag[] requiredFlags)
    : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var httpContext = context.HttpContext;
        var current = httpContext.Features.GetRequiredFeature<CurrentCharacterSession>();
        var gameFlags = await characterGameFlags.GetGameFlagsAsync(
            current.Session.CharacterId, httpContext.RequestAborted);
        if (!requiredFlags.Any(gameFlags.Contains))
        {
            context.Result = DeviceErrorResults.Create(httpContext, CharacterFeatureErrors.SkillRequired());
            return;
        }

        await next();
    }
}
