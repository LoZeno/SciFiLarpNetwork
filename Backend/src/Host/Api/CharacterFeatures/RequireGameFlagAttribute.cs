using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;
using SciFiLarpNetwork.Backend.Domain.Skills;

namespace SciFiLarpNetwork.Backend.Api.CharacterFeatures;

/// <summary>
/// Refuses a character action unless the signed-in character owns a skill with the game flag, or the flag's feature is
/// open to everyone (SPEC-55). Use it together with <see cref="RequireCharacterSessionAttribute"/>, which always runs
/// first; without that attribute every request fails. An improvement flag is refused.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class RequireGameFlagAttribute : TypeFilterAttribute
{
    private const int AfterTheSessionCheck = 1;

    public RequireGameFlagAttribute(GameFlag gameFlag)
        : base(typeof(GameFlagFilter))
    {
        GameFlag = FeatureGameFlags.Checked(gameFlag, nameof(gameFlag));
        Arguments = [gameFlag];
        Order = AfterTheSessionCheck;
    }

    public GameFlag GameFlag { get; }
}
