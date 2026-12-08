using System.ComponentModel.DataAnnotations;
using SciFiLarpNetwork.Backend.Domain.CharacterCategories;

namespace SciFiLarpNetwork.Backend.Api.CharacterCategories;

internal static class BaselineSkillEntries
{
    /// <summary>JSON can hold <c>null</c> list entries, which model validation does not reject on its own.</summary>
    public static IEnumerable<ValidationResult> Validate(IReadOnlyList<BaselineSkill>? skills)
    {
        if (skills is not null && skills.Any(skill => skill is null))
        {
            yield return new ValidationResult("A baseline skill entry is missing.", ["BaselineSkills"]);
        }
    }
}
