namespace SciFiLarpNetwork.Management.ViewModels.Substances;

/// <summary>The localization keys of the fixed roles and use modes the API sends as camel-case values.</summary>
internal static class SubstanceTexts
{
    public static string RoleKey(string role) => $"substances.role.{role}";

    public static string UseModeKey(string useMode) => $"substances.useMode.{useMode}";
}
