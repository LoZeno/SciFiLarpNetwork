namespace SciFiLarpNetwork.Management.ViewModels.CharacterCategories;

/// <summary>What differs between the species list and the character-type list: action names and texts.</summary>
/// <param name="ActionSuffix">The suffix of the list's Siren action names, such as <c>create-species</c>.</param>
internal sealed record CharacterCategoryKind(
    string ActionSuffix,
    string HeadingKey,
    string NewKey,
    string ShowArchivedKey,
    string NewTitleKey,
    string EditTitleKey,
    string ConfirmArchiveKey,
    string ConfirmUnarchiveKey,
    string ArchivedTagKey)
{
    public static CharacterCategoryKind Species { get; } = new(
        "species",
        "api.species",
        "characterCategories.newSpecies",
        "characterCategories.showArchivedSpecies",
        "characterCategories.newSpeciesTitle",
        "characterCategories.editSpeciesTitle",
        "characterCategories.confirmArchiveSpecies",
        "characterCategories.confirmUnarchiveSpecies",
        "characterCategories.speciesArchivedTag");

    public static CharacterCategoryKind CharacterType { get; } = new(
        "character-type",
        "api.characterTypes",
        "characterCategories.newCharacterType",
        "characterCategories.showArchivedCharacterTypes",
        "characterCategories.newCharacterTypeTitle",
        "characterCategories.editCharacterTypeTitle",
        "characterCategories.confirmArchiveCharacterType",
        "characterCategories.confirmUnarchiveCharacterType",
        "characterCategories.characterTypeArchivedTag");
}
