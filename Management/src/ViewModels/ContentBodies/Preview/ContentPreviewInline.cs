namespace SciFiLarpNetwork.Management.ViewModels.ContentBodies.Preview;

/// <summary>A run of story text with its emphasis.</summary>
public sealed record ContentPreviewInline(string Text, bool IsBold = false, bool IsItalic = false, bool IsCode = false);
