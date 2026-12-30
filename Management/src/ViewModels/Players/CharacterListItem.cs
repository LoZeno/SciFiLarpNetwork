namespace SciFiLarpNetwork.Management.ViewModels.Players;

/// <param name="DisplayName">
/// The running number and name, the player's name in search results, and localized status and archived tags.
/// </param>
/// <param name="SignInUserNameText">The labelled username of the character's sign-in credentials, when it has them.</param>
/// <param name="InboxLevelsText">
/// The address and the level of each inbox, one per line, for a reader; <see langword="null"/> for an administrator, who
/// has them in the character dialog.
/// </param>
public sealed record CharacterListItem(
    Guid CharacterId,
    Guid PlayerId,
    string Name,
    bool IsActive,
    bool IsArchived,
    string Href,
    string DisplayName,
    string? SignInUserNameText,
    string? InboxLevelsText)
{
    public bool HasSignInUserName => SignInUserNameText is not null;

    public bool HasInboxLevels => InboxLevelsText is not null;
}
