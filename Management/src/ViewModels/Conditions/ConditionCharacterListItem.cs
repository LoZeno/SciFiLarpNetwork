namespace SciFiLarpNetwork.Management.ViewModels.Conditions;

/// <param name="ConditionsHref">The character's conditions, as advertised by the API.</param>
/// <param name="DisplayName">The running number, name, player's name, and a localized tag for archived characters.</param>
public sealed record ConditionCharacterListItem(Guid CharacterId, string ConditionsHref, string DisplayName);
