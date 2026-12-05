namespace SciFiLarpNetwork.Management.ViewModels.AdministratorAccounts;

/// <summary>How a new-account request ended, which decides whether the dialog stays open for another try.</summary>
public enum AdministratorAccountSubmitOutcome
{
    Saved,

    /// <summary>The request failed, but saving again can succeed, so the dialog stays open.</summary>
    Failed,

    /// <summary>The signed-in account is no longer an administrator, so saving again cannot succeed.</summary>
    LostAuthority
}
