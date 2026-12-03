using SciFiLarpNetwork.Backend.Domain.ContentTrees;
using SciFiLarpNetwork.Backend.Domain.Datapads;
using SciFiLarpNetwork.Backend.Domain.Items;
using SciFiLarpNetwork.Backend.Domain.Skills;

namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <summary>Checks the rules of typed datapad, folder and file values that need no stored data.</summary>
public static class DatapadValidator
{
    /// <param name="isCreation">A new datapad may leave the access code blank to get a random one.</param>
    /// <returns><see langword="null"/> when valid; otherwise the outcome of the first failed check.</returns>
    public static DatapadOutcome? Validate(DatapadDefinition definition, bool isCreation) =>
        !CatalogNames.IsValid(definition.Name) ? DatapadOutcome.InvalidName
        : !ItemTexts.IsValidText(definition.Description) ? DatapadOutcome.InvalidDescription
        : !IsValidAccessCode(definition.AccessCode, isCreation) ? DatapadOutcome.InvalidAccessCode
        : !DatapadTexts.IsValidHackingDifficulty(definition.HackingDifficulty) ? DatapadOutcome.InvalidHackingDifficulty
        : null;

    public static DatapadOutcome? Validate(DatapadFolderDefinition definition) =>
        !ContentTree.IsValidName(definition.Name) ? DatapadOutcome.InvalidFolderName
        : !ContentTree.IsValidLevel(definition.EncryptionLevel) ? DatapadOutcome.InvalidEncryptionLevel
        : null;

    public static DatapadOutcome? Validate(DatapadFileDefinition definition) =>
        !ContentTree.IsValidName(definition.Title) ? DatapadOutcome.InvalidFileTitle
        : !DatapadTexts.IsValidBody(definition.Body) ? DatapadOutcome.InvalidBody
        : !ContentTree.IsValidLevel(definition.EncryptionLevel) ? DatapadOutcome.InvalidEncryptionLevel
        : null;

    private static bool IsValidAccessCode(string? accessCode, bool isCreation) =>
        (isCreation && string.IsNullOrWhiteSpace(accessCode)) || DatapadAccessCodes.IsValid(accessCode);
}
