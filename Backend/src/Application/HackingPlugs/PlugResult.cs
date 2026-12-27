namespace SciFiLarpNetwork.Backend.Application.HackingPlugs;

/// <param name="Value">The resulting state when the command succeeded.</param>
public sealed record PlugResult<T>(PlugOutcome Outcome, T? Value)
    where T : class;
