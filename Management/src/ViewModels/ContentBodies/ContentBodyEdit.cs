namespace SciFiLarpNetwork.Management.ViewModels.ContentBodies;

/// <summary>A body text with the selection to show after a toolbar change.</summary>
public sealed record ContentBodyEdit(string Text, int SelectionStart, int SelectionEnd);
