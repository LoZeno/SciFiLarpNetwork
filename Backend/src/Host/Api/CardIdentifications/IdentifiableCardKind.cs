using SciFiLarpNetwork.Backend.Api.CharacterFeatures;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.CardIdentifications;

/// <summary>What sets the identification of one kind of card apart in the API.</summary>
/// <param name="Name">The kind in class and action names, for example <c>item</c>.</param>
/// <param name="WrongKindCode">The error code for a known card of another kind.</param>
internal sealed record IdentifiableCardKind(
    CopySubjectKind Kind,
    string Name,
    string Relation,
    string Route,
    string TitleKey,
    string WrongKindCode,
    IReadOnlyList<GameFlag> RequiredFlags)
{
    public static IdentifiableCardKind Item { get; } = new(
        CopySubjectKind.Item, "item", SirenRelations.ItemIdentification, "/api/v1/device/item-identification",
        "itemIdentification.identifyItem", CardIdentificationErrors.NotAnItem, []);

    public static IdentifiableCardKind Substance { get; } = new(
        CopySubjectKind.Substance, "substance", SirenRelations.SubstanceIdentification,
        "/api/v1/device/substance-identification", "substanceIdentification.identifySubstance",
        CardIdentificationErrors.NotASubstance,
        [GameFlag.GivesChemicalIdentification, GameFlag.GivesToxinIdentification]);

    public CharacterFeature Feature => new(Relation, Route, TitleKey, RequiredFlags);
}
