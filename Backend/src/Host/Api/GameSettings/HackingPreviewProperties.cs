using SciFiLarpNetwork.Backend.Domain.Hacking;

namespace SciFiLarpNetwork.Backend.Api.GameSettings;

/// <param name="Rows">One row for each number from 1 to <see cref="HackingPreview.HighestLevel"/>.</param>
public sealed record HackingPreviewProperties(IReadOnlyList<HackingPreviewRow> Rows);
