using SciFiLarpNetwork.Backend.Domain.Copies;

namespace SciFiLarpNetwork.Backend.Infrastructure.Workbenches;

internal static class WorkbenchCatalogs
{
    private static readonly ItemWorkbenchCatalog Items = new();
    private static readonly SubstanceWorkbenchCatalog Substances = new();

    public static IWorkbenchCatalog Of(CopySubjectKind kind) =>
        kind switch
        {
            CopySubjectKind.Item => Items,
            CopySubjectKind.Substance => Substances,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "No workbench uses this kind of card.")
        };
}
