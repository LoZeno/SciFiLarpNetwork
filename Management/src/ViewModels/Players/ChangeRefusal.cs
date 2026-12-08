using System.Globalization;
using SciFiLarpNetwork.Management.Api;

namespace SciFiLarpNetwork.Management.ViewModels.Players;

/// <summary>The skills or talents the server names when it refuses a character change.</summary>
internal static class ChangeRefusal
{
    private const string ErrorKey = "affected";

    /// <summary>The line listing the names, or <see langword="null"/> when the failure names none.</summary>
    public static string? AffectedNames(Exception failure, Func<string, string> translate) =>
        failure is ManagementApiException apiFailure && apiFailure.Errors.TryGetValue(ErrorKey, out var names) && names.Count > 0
            ? string.Format(CultureInfo.CurrentCulture, translate("characterSkills.affected"), string.Join(", ", names))
            : null;
}
