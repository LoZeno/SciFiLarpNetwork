using System.ComponentModel.DataAnnotations;

namespace SciFiLarpNetwork.Backend.Api.Skills;

internal static class PrerequisiteGroupEntries
{
    /// <summary>JSON can hold <c>null</c> list entries, which model validation does not reject on its own.</summary>
    public static IEnumerable<ValidationResult> Validate(Guid[][]? groups)
    {
        if (groups is not null && groups.Any(group => group is null))
        {
            yield return new ValidationResult("A prerequisite group is missing.", ["PrerequisiteGroups"]);
        }
    }
}
