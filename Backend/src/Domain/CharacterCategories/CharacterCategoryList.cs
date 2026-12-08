namespace SciFiLarpNetwork.Backend.Domain.CharacterCategories;

/// <summary>
/// The two administrator-defined lists a character may belong to. Both follow the same rules.
/// </summary>
/// <remarks>Members are persisted by name, so renaming a member is a breaking change to stored documents.</remarks>
public enum CharacterCategoryList
{
    Species,
    CharacterType
}
