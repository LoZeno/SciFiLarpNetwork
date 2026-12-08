namespace SciFiLarpNetwork.Backend.Domain.CharacterCategories;

/// <summary>
/// A species or character type picked for a character, with what the entry gave when it was picked or last updated on
/// the character; later edits to the entry do not change it.
/// </summary>
/// <param name="BaselineTalentId">A character type's baseline talent; always <see langword="null"/> for a species.</param>
/// <param name="BaselineSkills">A species' baseline skills; always empty for a character type.</param>
public sealed record CharacterCategoryPick(Guid EntryId, Guid? BaselineTalentId, IReadOnlyList<BaselineSkill> BaselineSkills)
{
    /// <summary>Compares the baseline skills by value, in order, so a stored pick equals the same pick made again.</summary>
    public bool Equals(CharacterCategoryPick? other) =>
        other is not null &&
        EntryId == other.EntryId &&
        BaselineTalentId == other.BaselineTalentId &&
        BaselineSkills.SequenceEqual(other.BaselineSkills);

    public override int GetHashCode() => HashCode.Combine(EntryId, BaselineTalentId, BaselineSkills.Count);
}
