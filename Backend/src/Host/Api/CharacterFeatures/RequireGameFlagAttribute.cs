using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;
using SciFiLarpNetwork.Backend.Domain.Skills;

namespace SciFiLarpNetwork.Backend.Api.CharacterFeatures;

/// <summary>
/// Refuses a character action unless the signed-in character owns a skill with one of the game flags, or the feature of
/// one of them is open to everyone (SPEC-55). Use it together with <see cref="RequireCharacterSessionAttribute"/>, which
/// always runs first; without that attribute every request fails. An improvement flag is refused.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class RequireGameFlagAttribute : TypeFilterAttribute
{
    private const int AfterTheSessionCheck = 1;

    /// <param name="gameFlag">A flag that opens the action.</param>
    /// <param name="alternatives">Other flags that open it too, each on its own.</param>
    public RequireGameFlagAttribute(GameFlag gameFlag, params GameFlag[] alternatives)
        : base(typeof(GameFlagFilter))
    {
        GameFlag[] gameFlags = [gameFlag, .. alternatives];
        GameFlags = FeatureGameFlags.Checked(gameFlags, nameof(gameFlag));
        Arguments = [gameFlags];
        Order = AfterTheSessionCheck;
    }

    public IReadOnlyList<GameFlag> GameFlags { get; }
}
