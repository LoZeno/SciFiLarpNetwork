namespace SciFiLarpNetwork.Backend.Application.CharacterCategories;

/// <summary>The species or character type of a character.</summary>
public sealed record CharacterCategoryReference(Guid EntryId, string Name, bool IsArchived);
