namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <param name="Search">Matches datapads whose name, description, current folder names, or current file titles or
/// bodies contain the text, ignoring case; blank matches everything.</param>
/// <param name="PageNumber">The one-based page; pages hold <see cref="PageSize"/> datapads ordered by name.</param>
public sealed record DatapadQuery(string? Search, bool IncludeArchived, int PageNumber)
{
    public const int PageSize = 50;
}
