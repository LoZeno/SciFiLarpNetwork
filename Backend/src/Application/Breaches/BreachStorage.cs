namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <summary>
/// An open Storage as a hacker sees it (WEBFORM-11). What is inside a locked folder is left out, so nobody learns that it
/// is there.
/// </summary>
/// <param name="Label">The address the hacker saw in the list of nodes.</param>
public sealed record BreachStorage(
    Guid NodeId,
    string Label,
    IReadOnlyList<BreachFolder> Folders,
    IReadOnlyList<BreachFile> Files);
