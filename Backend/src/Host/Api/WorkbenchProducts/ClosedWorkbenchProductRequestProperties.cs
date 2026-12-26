namespace SciFiLarpNetwork.Backend.Api.WorkbenchProducts;

/// <param name="Succeeded">Whether the closed request had been carried out; if not, it never will be.</param>
public sealed record ClosedWorkbenchProductRequestProperties(bool Succeeded);
