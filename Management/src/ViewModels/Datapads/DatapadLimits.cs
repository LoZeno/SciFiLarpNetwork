namespace SciFiLarpNetwork.Management.ViewModels.Datapads;

/// <summary>The limits the datapad dialogs apply, as the API advertises them.</summary>
public sealed record DatapadLimits(
    int MaximumNameLength,
    int MaximumTextLength,
    int MinimumAccessCodeLength,
    int MaximumAccessCodeLength,
    int MaximumFolderNameLength,
    int MaximumBodyLength,
    int MaximumMediaPerFile);
