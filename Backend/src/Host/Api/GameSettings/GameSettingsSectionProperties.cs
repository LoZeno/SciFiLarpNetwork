namespace SciFiLarpNetwork.Backend.Api.GameSettings;

/// <param name="Title">The localized name of the section.</param>
/// <param name="Description">What the section changes and when a change applies, localized.</param>
/// <param name="Version">The version a save must send; 0 while nothing was saved.</param>
/// <param name="Values">The values in force.</param>
/// <param name="Defaults">The values of a new installation; saving them restores the defaults.</param>
public sealed record GameSettingsSectionProperties<TValues>(
    string Title,
    string Description,
    long Version,
    TValues Values,
    TValues Defaults);
