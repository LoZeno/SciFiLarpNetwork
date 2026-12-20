namespace SciFiLarpNetwork.Backend.Api.ContentBodies;

/// <summary>A run of text with its emphasis.</summary>
public sealed record ContentInlineProperties(string Text, bool IsBold, bool IsItalic, bool IsCode);
