namespace SciFiLarpNetwork.Management.Api.HackingPlugs;

/// <param name="Code"><see langword="null"/> when a creation was repeated, because the code can't be read again.</param>
internal sealed record HackingPlugCodeProperties(HackingPlugProperties Plug, string? Code);
