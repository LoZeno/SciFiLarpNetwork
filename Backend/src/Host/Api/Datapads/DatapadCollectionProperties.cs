namespace SciFiLarpNetwork.Backend.Api.Datapads;

/// <summary>A page of datapads, with the limits the datapad dialogs and printing apply.</summary>
/// <param name="Search">The search text the page matches, or <see langword="null"/> for every datapad.</param>
public sealed record DatapadCollectionProperties(
    string Title,
    string Description,
    string? Search,
    bool IncludesArchived,
    int PageNumber,
    int PageCount,
    long TotalCount,
    int MaximumNameLength,
    int MaximumTextLength,
    int MinimumAccessCodeLength,
    int MaximumAccessCodeLength,
    int MaximumFolderNameLength,
    int MaximumBodyLength,
    int MaximumMediaPerFile,
    int MaximumItems,
    int MaximumCopiesPerDatapad,
    int MaximumCards);
