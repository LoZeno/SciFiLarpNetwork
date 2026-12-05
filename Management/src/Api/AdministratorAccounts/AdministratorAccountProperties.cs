namespace SciFiLarpNetwork.Management.Api.AdministratorAccounts;

internal sealed record AdministratorAccountProperties(
    Guid AccountId,
    string UserName,
    string Role,
    DateTimeOffset CreatedAtUtc);
