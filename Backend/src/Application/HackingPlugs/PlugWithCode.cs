namespace SciFiLarpNetwork.Backend.Application.HackingPlugs;

/// <param name="Code">
/// The new code, in groups; this is the only time it can be read. <see langword="null"/> for a creation that was
/// repeated: the plug was made the first time, and its code can only be regenerated.
/// </param>
public sealed record PlugWithCode(PlugSummary Plug, string? Code);
