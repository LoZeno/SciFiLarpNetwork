using SciFiLarpNetwork.Backend.Api.CharacterCards;
using SciFiLarpNetwork.Backend.Api.Items;
using SciFiLarpNetwork.Backend.Api.News;
using SciFiLarpNetwork.Backend.Api.Skills;
using SciFiLarpNetwork.Backend.Api.WorkbenchProducts;
using SciFiLarpNetwork.Backend.Application.Datapads;

namespace SciFiLarpNetwork.Backend.Api.Datapads;

/// <summary>
/// Maps datapad command outcomes to stable Siren error codes. Each code is also its localization key. Codes whose text
/// is neutral are shared with news, items and other catalogs.
/// </summary>
public static class DatapadErrors
{
    public const string InvalidDatapadId = "errors.invalidDatapadId";
    public const string InvalidAccessCode = "errors.invalidDatapadAccessCode";
    public const string AccessCodeAlreadyUsed = "errors.datapadAccessCodeAlreadyUsed";
    public const string InvalidHackingDifficulty = "errors.invalidDatapadHackingDifficulty";
    public const string DatapadIdInUse = "errors.datapadIdInUse";
    public const string InvalidFolderName = "errors.invalidDatapadFolderName";
    public const string InvalidFileTitle = "errors.invalidDatapadFileTitle";
    public const string InvalidFileBody = "errors.invalidDatapadFileBody";
    public const string InvalidEncryptionLevel = "errors.invalidEncryptionLevel";
    public const string UnknownFolder = "errors.unknownDatapadFolder";
    public const string NameUsedInFolder = "errors.datapadNameUsedInFolder";
    public const string MoveIntoItself = "errors.datapadMoveIntoItself";
    public const string TooManyItems = "errors.tooManyDatapadItems";
    public const string FolderNotEmpty = "errors.datapadFolderNotEmpty";
    public const string RestoreLowersLevel = "errors.datapadRestoreLowersLevel";
    public const string TooManyMedia = "errors.tooManyDatapadFileMedia";
    public const string NoDatapadsSelected = "errors.noDatapadsSelected";
    public const string InvalidCopyCount = "errors.invalidDatapadCopyCount";
    public const string TooManyCards = "errors.tooManyDatapadCards";
    public const string UnknownDatapads = "errors.unknownDatapads";
    public const string DatapadArchived = "errors.datapadArchived";
    public const string PrintIdInUse = "errors.datapadPrintIdInUse";

    /// <summary>The error detail listing the requested datapads that do not exist.</summary>
    public const string DatapadIdsErrorKey = "datapadIds";

    public static ApiException ToApiException(DatapadOutcome outcome) =>
        outcome switch
        {
            DatapadOutcome.NotFound => Create(StatusCodes.Status404NotFound, ApiErrorCodes.NotFound),
            DatapadOutcome.NameAlreadyUsed => Create(StatusCodes.Status409Conflict, CatalogErrors.NameAlreadyUsed),
            DatapadOutcome.AccessCodeAlreadyUsed => Create(StatusCodes.Status409Conflict, AccessCodeAlreadyUsed),
            DatapadOutcome.IdInUse => Create(StatusCodes.Status409Conflict, DatapadIdInUse),
            DatapadOutcome.NameUsedInFolder => Create(StatusCodes.Status409Conflict, NameUsedInFolder),
            DatapadOutcome.FolderNotEmpty => Create(StatusCodes.Status409Conflict, FolderNotEmpty),
            DatapadOutcome.RestoreLowersLevel => Create(StatusCodes.Status409Conflict, RestoreLowersLevel),
            DatapadOutcome.PrintIdInUse => Create(StatusCodes.Status409Conflict, PrintIdInUse),
            DatapadOutcome.ConcurrentChange => Create(StatusCodes.Status409Conflict, CatalogErrors.ConcurrentChange),
            DatapadOutcome.InvalidId => BadRequest(InvalidDatapadId),
            DatapadOutcome.InvalidName => BadRequest(CatalogErrors.InvalidName),
            DatapadOutcome.InvalidDescription => BadRequest(ItemErrors.InvalidLongDescription),
            DatapadOutcome.InvalidAccessCode => BadRequest(InvalidAccessCode),
            DatapadOutcome.InvalidHackingDifficulty => BadRequest(InvalidHackingDifficulty),
            DatapadOutcome.InvalidFolderName => BadRequest(InvalidFolderName),
            DatapadOutcome.InvalidFileTitle => BadRequest(InvalidFileTitle),
            DatapadOutcome.InvalidBody => BadRequest(InvalidFileBody),
            DatapadOutcome.InvalidEncryptionLevel => BadRequest(InvalidEncryptionLevel),
            DatapadOutcome.UnknownFolder => BadRequest(UnknownFolder),
            DatapadOutcome.MoveIntoItself => BadRequest(MoveIntoItself),
            DatapadOutcome.TooManyItems => BadRequest(TooManyItems),
            DatapadOutcome.ExternalImage => BadRequest(NewsErrors.ExternalImage),
            DatapadOutcome.MissingMediaText => BadRequest(NewsErrors.MissingMediaText),
            DatapadOutcome.InvalidMediaReference => BadRequest(NewsErrors.InvalidMediaReference),
            DatapadOutcome.TooManyMedia => BadRequest(TooManyMedia),
            DatapadOutcome.UnknownMedia => BadRequest(NewsErrors.UnknownMedia),
            DatapadOutcome.OptionsOnPicture => BadRequest(NewsErrors.OptionsOnPicture),
            DatapadOutcome.NoDatapadsSelected => BadRequest(NoDatapadsSelected),
            DatapadOutcome.InvalidCopyCount => BadRequest(InvalidCopyCount),
            DatapadOutcome.TooManyCards => BadRequest(TooManyCards),
            DatapadOutcome.UnknownDatapads => BadRequest(UnknownDatapads),
            DatapadOutcome.DatapadArchived => BadRequest(DatapadArchived),
            DatapadOutcome.InvalidPrintId => BadRequest(ItemErrors.InvalidPrintId),
            DatapadOutcome.NoCopiesSelected => BadRequest(ItemErrors.NoCopiesSelected),
            DatapadOutcome.UnknownCopies => BadRequest(ItemErrors.UnknownCopies),
            DatapadOutcome.UnknownProducts => BadRequest(WorkbenchProductErrors.UnknownProducts),
            DatapadOutcome.ProductAlreadyPrinted =>
                Create(StatusCodes.Status409Conflict, WorkbenchProductErrors.ProductAlreadyPrinted),
            DatapadOutcome.ProductCancelled => Create(StatusCodes.Status409Conflict, WorkbenchProductErrors.ProductCancelled),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A successful outcome is not an error.")
        };

    public static T Unwrap<T>(DatapadResult<T> result)
        where T : class =>
        result switch
        {
            { Outcome: DatapadOutcome.Succeeded, Value: { } value } => value,
            { Outcome: DatapadOutcome.UnknownDatapads } => throw WithIds(UnknownDatapads, DatapadIdsErrorKey, result.UnknownIds),
            { Outcome: DatapadOutcome.UnknownCopies } =>
                throw WithIds(ItemErrors.UnknownCopies, ItemErrors.CopyIdsErrorKey, result.UnknownIds),
            { Outcome: DatapadOutcome.UnknownProducts } =>
                throw WithIds(WorkbenchProductErrors.UnknownProducts, WorkbenchProductErrors.ProductIdsErrorKey, result.UnknownIds),
            _ => throw ToApiException(result.Outcome)
        };

    public static ApiException RenderingFailed() => CharacterCardErrors.RenderingFailed();

    private static ApiException WithIds(string code, string key, IReadOnlyList<Guid> ids) =>
        new(StatusCodes.Status400BadRequest, code, code,
            new Dictionary<string, IReadOnlyList<string>> { [key] = [.. ids.Select(id => id.ToString("D"))] });

    private static ApiException BadRequest(string code) => Create(StatusCodes.Status400BadRequest, code);

    private static ApiException Create(int statusCode, string code) => new(statusCode, code, code);
}
