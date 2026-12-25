using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.Workbenches;

namespace SciFiLarpNetwork.Backend.Infrastructure.Workbenches;

/// <summary>What a mix of cards matches at one moment.</summary>
/// <param name="ProductKind">Set, with <paramref name="ProductSubjectId"/>, unless the mix matches nothing.</param>
internal sealed record WorkbenchMix(
    WorkbenchMatch Match,
    CopySubjectKind? ProductKind,
    Guid? ProductSubjectId,
    int RecipeLevel)
{
    public static WorkbenchMix Nothing { get; } = new(WorkbenchMatch.Nothing, null, null, 0);
}
