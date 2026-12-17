namespace SciFiLarpNetwork.Management.ViewModels.Players;

/// <param name="DisplayName">
/// The running number and name, the player's name in search results, and localized status and archived tags.
/// </param>
/// <param name="SignInUserNameText">The labelled username of the character's sign-in credentials, when it has them.</param>
public sealed record CharacterListItem(
    Guid CharacterId,
    Guid PlayerId,
    string Name,
    bool IsActive,
    bool IsArchived,
    string Href,
    string DisplayName,
    string? SignInUserNameText)
{
    public bool HasSignInUserName => SignInUserNameText is not null;
}
