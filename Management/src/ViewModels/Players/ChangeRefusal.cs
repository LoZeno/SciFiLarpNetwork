using System.Globalization;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Api.Players.Refusals;

namespace SciFiLarpNetwork.Management.ViewModels.Players;

/// <summary>The skills or talents the server names when it refuses a character change.</summary>
internal static class ChangeRefusal
{
    private const string ErrorKey = "affected";

    /// <summary>
    /// One line per skill or talent with the prerequisites it misses; one line listing the names when no prerequisite
    /// is missing; or <see langword="null"/> when the failure names none.
    /// </summary>
    public static string? AffectedNames(ManagementApiException failure, Func<string, string> translate)
    {
        if (failure.AffectedEntries.Any(entry => entry.UnmetRequirements.Count > 0))
        {
            return string.Join(Environment.NewLine, failure.AffectedEntries.Select(entry => EntryLine(entry, translate)));
        }

        return failure.Errors.TryGetValue(ErrorKey, out var names) && names.Count > 0
            ? Format(translate("characterSkills.affected"), string.Join(", ", names))
            : null;
    }

    private static string EntryLine(AffectedEntry entry, Func<string, string> translate) =>
        entry.UnmetRequirements.Count == 0
            ? entry.Name
            : Format(translate("characterSkills.unmetRequirements"), entry.Name,
                string.Join("; ", entry.UnmetRequirements.Select(requirement => RequirementText(requirement, translate))));

    private static string RequirementText(UnmetRequirement requirement, Func<string, string> translate) =>
        Format(translate($"characterSkills.requirement.{requirement.Kind}"),
            string.Join(translate("characterSkills.requirementOr"), requirement.AnyOf));

    private static string Format(string text, params object[] values) =>
        string.Format(CultureInfo.CurrentCulture, text, values);
}
