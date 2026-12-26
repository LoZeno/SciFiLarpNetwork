using SciFiLarpNetwork.Backend.Domain.Skills;

namespace SciFiLarpNetwork.Backend.Api.CharacterFeatures;

/// <summary>
/// A feature on the character home (WEBFORM-38). Register each one as a singleton; the home lists them in registration
/// order. Listing a feature grants nothing: its endpoints carry
/// <see cref="NetworkSignIn.RequireCharacterSessionAttribute"/>, and <see cref="RequireGameFlagAttribute"/> with the
/// same flags when it needs one.
/// </summary>
/// <param name="Relation">The link relation clients recognise the feature by.</param>
/// <param name="Path">The address of its resource, without the path base.</param>
/// <param name="TitleKey">The localization key of its name.</param>
/// <param name="RequiredFlags">The game flags that open the feature: a character needs any one of them, unless game
/// masters opened that flag's feature to everyone (SPEC-55). Every character may always open a feature without flags.
/// An improvement flag is refused.</param>
/// <param name="RequiresInbox">Whether the character needs an open inbox on the signed-in network. Its endpoints
/// check this themselves and answer <c>errors.noSenderInbox</c>.</param>
/// <param name="RequiresProductToCollect">Whether the home lists the feature only while a workbench product waits for the
/// character. Its endpoints stay open.</param>
public sealed record CharacterFeature(
    string Relation,
    string Path,
    string TitleKey,
    IReadOnlyList<GameFlag>? RequiredFlags = null,
    bool RequiresInbox = false,
    bool RequiresProductToCollect = false)
{
    public IReadOnlyList<GameFlag> RequiredFlags { get; } =
        FeatureGameFlags.Checked(RequiredFlags ?? [], nameof(RequiredFlags));

    public bool IsOpenTo(CharacterAccess access) =>
        (access.HasOpenInbox || !RequiresInbox)
        && (access.HasProductToCollect || !RequiresProductToCollect)
        && (RequiredFlags.Count == 0 || RequiredFlags.Any(access.GameFlags.Contains));
}
