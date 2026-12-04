namespace SciFiLarpNetwork.Management.ViewModels.AdministratorAccounts;

/// <param name="RoleTitle">The localized role name.</param>
/// <param name="CreatedAt">The creation time in local time.</param>
public sealed record AdministratorAccountListItem(
    Guid AccountId,
    string UserName,
    string Role,
    string RoleTitle,
    string CreatedAt,
    string Href)
{
    public bool IsAdministrator => Role == AdministratorRoles.Administrator;
}
