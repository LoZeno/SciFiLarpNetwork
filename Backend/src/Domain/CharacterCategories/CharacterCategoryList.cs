namespace SciFiLarpNetwork.Backend.Domain.CharacterCategories;

/// <summary>
/// The two administrator-defined lists a character may belong to. Both share naming, uniqueness and archiving; a
/// species gives baseline skills, a character type a talent limit and a baseline talent.
/// </summary>
/// <remarks>Members are persisted by name, so renaming a member is a breaking change to stored documents.</remarks>
public enum CharacterCategoryList
{
    Species,
    CharacterType
}
