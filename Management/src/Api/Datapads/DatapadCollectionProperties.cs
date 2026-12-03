namespace SciFiLarpNetwork.Management.Api.Datapads;

/// <param name="MaximumItems">The most folders and files one datapad holds together.</param>
internal sealed record DatapadCollectionProperties(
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
