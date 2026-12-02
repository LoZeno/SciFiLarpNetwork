namespace SciFiLarpNetwork.Management.ViewModels.Media;

/// <param name="Origin">The API name of the origin; <see langword="null"/> for every origin.</param>
public sealed record MediaOriginChoice(string? Origin, string Label);
