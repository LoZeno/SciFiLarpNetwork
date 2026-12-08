namespace SciFiLarpNetwork.Backend.Domain.CharacterCategories;

/// <summary>A species or character type picked for a character.</summary>
/// <param name="BaselineTalentId">
/// The entry's baseline talent when it was picked or last updated on the character; later edits to the entry do not
/// change it.
/// </param>
public sealed record CharacterCategoryPick(Guid EntryId, Guid? BaselineTalentId);
