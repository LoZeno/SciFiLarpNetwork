using Microsoft.AspNetCore.Http.Features;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Domain.Datapads;

namespace SciFiLarpNetwork.Backend.Api.DatapadReaders;

/// <summary>The warning about a character who typed too many wrong access codes, on any screen that takes them.</summary>
internal static class AccessCodeGuessing
{
    /// <summary>Names the character in the warning, so game masters can tell who is guessing codes.</summary>
    /// <param name="retryAfter">How long the character has to wait; without a wait nothing is recorded.</param>
    public static Task RecordAsync(HttpContext httpContext, TimeSpan? retryAfter, CancellationToken cancellationToken)
    {
        var character = httpContext.Features.GetRequiredFeature<CurrentCharacterSession>().Session;
        return RecordAsync(httpContext, character.CharacterId, character.Name, retryAfter, cancellationToken);
    }

    /// <summary>As the other overload, for a character who is not signed in, such as a hacker (SPEC-68).</summary>
    public static async Task RecordAsync(HttpContext httpContext, Guid characterId, string characterName, TimeSpan? retryAfter,
        CancellationToken cancellationToken)
    {
        if (retryAfter is not { } wait)
        {
            return;
        }

        var source = $"character \"{characterName}\" ({characterId}) at {RateLimitRejections.ClientAddress(httpContext)}";
        await RateLimitRejections.RecordAsync(httpContext, DatapadAccessCodes.WrongCodeWindow, wait,
            "datapad access code", characterId.ToString("D"), _ => Task.FromResult(source), cancellationToken);
    }
}
