using SciFiLarpNetwork.Backend.Domain.Skills;

namespace SciFiLarpNetwork.Backend.Api.CharacterFeatures;

/// <summary>
/// A feature on the character home (WEBFORM-38). Register each one as a singleton; the home lists them in registration
/// order. Listing a feature grants nothing: its endpoints carry
/// <see cref="NetworkSignIn.RequireCharacterSessionAttribute"/>, and <see cref="RequireGameFlagAttribute"/> with the
/// same flag when it needs one.
/// </summary>
/// <param name="Relation">The link relation clients recognise the feature by.</param>
/// <param name="Path">The address of its resource, without the path base.</param>
/// <param name="TitleKey">The localization key of its name.</param>
/// <param name="RequiredFlag">The game flag a character needs, unless game masters opened the flag's feature to
/// everyone (SPEC-55); <see langword="null"/> when every character may always open it. An improvement flag is
/// refused.</param>
/// <param name="RequiresInbox">Whether the character needs an open inbox on the signed-in network. Its endpoints
/// check this themselves and answer <c>errors.noSenderInbox</c>.</param>
public sealed record CharacterFeature(
    string Relation,
    string Path,
    string TitleKey,
    GameFlag? RequiredFlag = null,
    bool RequiresInbox = false)
{
    public GameFlag? RequiredFlag { get; } =
        RequiredFlag is { } flag ? FeatureGameFlags.Checked(flag, nameof(RequiredFlag)) : null;

    public bool IsOpenTo(IReadOnlySet<GameFlag> gameFlags, bool hasOpenInbox) =>
        (hasOpenInbox || !RequiresInbox)
        && (RequiredFlag is not { } requiredFlag || gameFlags.Contains(requiredFlag));
}
