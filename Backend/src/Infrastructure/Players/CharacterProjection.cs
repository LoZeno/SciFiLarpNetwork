using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.Characters;
using SciFiLarpNetwork.Backend.Domain.Conditions;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Players;

public partial class CharacterProjection : SingleStreamProjection<CharacterDocument, Guid>
{
    public CharacterProjection()
    {
        IncludeType<CharacterCreated>();
        IncludeType<CharacterDetailsChanged>();
        IncludeType<CharacterSpeciesChanged>();
        IncludeType<CharacterTypeChanged>();
        IncludeType<CharacterBaselinesUpdated>();
        IncludeType<CharacterExperienceChanged>();
        IncludeType<CharacterKindChanged>();
        IncludeType<CharacterNetworksChanged>();
        IncludeType<CharacterInboxesChanged>();
        IncludeType<CharacterStatusChanged>();
        IncludeType<CharacterStatValuesChanged>();
        IncludeType<CharacterSkillsChanged>();
        IncludeType<CharacterConditionAssigned>();
        IncludeType<CharacterConditionRemoved>();
        IncludeType<CharacterQrIdentifierRegenerated>();
        IncludeType<CharacterCredentialsCreated>();
        IncludeType<CharacterCredentialsRemoved>();
        IncludeType<CharacterArchived>();
        IncludeType<CharacterUnarchived>();
    }

    public override CharacterDocument? Evolve(CharacterDocument? snapshot, Guid id, IEvent e) =>
        e.Data switch
        {
            CharacterCreated created => new CharacterDocument(
                created.CharacterId,
                created.Number,
                created.PlayerId,
                created.Name,
                created.NormalizedName,
                created.Title,
                created.Species,
                created.Gender,
                created.CharacterType,
                created.ExperiencePoints,
                CharacterStatus.Active,
                DeathDate: null,
                created.Kind,
                [.. created.NetworkIds],
                created.DefaultNetworkRemoved,
                created.QrIdentifier,
                [.. created.StatValues],
                IsArchived: false),
            CharacterDetailsChanged changed when snapshot is not null => snapshot with
            {
                Name = changed.Name,
                NormalizedName = changed.NormalizedName,
                Title = changed.Title,
                Gender = changed.Gender,
                ExperiencePoints = changed.ExperiencePoints
            },
            CharacterSpeciesChanged species when snapshot is not null => snapshot with { Species = species.Species },
            CharacterTypeChanged type when snapshot is not null => snapshot with { CharacterType = type.CharacterType },
            CharacterBaselinesUpdated baseline when snapshot is not null => snapshot with
            {
                Species = snapshot.Species is { } species ? species with { BaselineSkills = baseline.SpeciesBaselineSkills } : null,
                CharacterType = snapshot.CharacterType is { } type
                    ? type with { BaselineTalentId = baseline.CharacterTypeBaselineTalentId }
                    : null
            },
            CharacterExperienceChanged experience when snapshot is not null => snapshot with
            {
                ExperiencePoints = experience.ExperiencePoints
            },
            CharacterKindChanged kind when snapshot is not null => snapshot with { Kind = kind.Kind },
            CharacterNetworksChanged networks when snapshot is not null => snapshot with
            {
                NetworkIds = [.. networks.NetworkIds],
                DefaultNetworkRemoved = networks.DefaultNetworkRemoved
            },
            CharacterInboxesChanged when snapshot is not null => snapshot with { },
            CharacterStatusChanged status when snapshot is not null => snapshot with
            {
                Status = status.Status,
                DeathDate = status.DeathDate
            },
            CharacterStatValuesChanged values when snapshot is not null => snapshot with
            {
                StatValues = Merge(snapshot.StatValues, values.Values)
            },
            CharacterSkillsChanged skills when snapshot is not null => snapshot with
            {
                TalentIds = [.. skills.TalentIds],
                SkillPurchases = [.. skills.Purchases]
            },
            CharacterConditionAssigned assigned when snapshot is not null => snapshot with
            {
                Conditions = [.. snapshot.Conditions, new ConditionAssignment(assigned.ConditionId, assigned.OccurredAtUtc)]
            },
            CharacterConditionRemoved removed when snapshot is not null => snapshot with
            {
                Conditions = [.. snapshot.Conditions.Where(condition => condition.ConditionId != removed.ConditionId)]
            },
            CharacterQrIdentifierRegenerated qr when snapshot is not null => snapshot with { QrIdentifier = qr.QrIdentifier },
            CharacterCredentialsCreated credentials when snapshot is not null => snapshot with
            {
                Credentials = new CharacterCredentials(credentials.CredentialsId, credentials.UserName)
            },
            CharacterCredentialsRemoved when snapshot is not null => snapshot with { Credentials = null },
            CharacterArchived when snapshot is not null => snapshot with { IsArchived = true },
            CharacterUnarchived when snapshot is not null => snapshot with { IsArchived = false },
            _ => snapshot
        };

    private static CharacterStatValue[] Merge(CharacterStatValue[] current, IReadOnlyList<CharacterStatValue> changes)
    {
        var changedIds = changes.Select(change => change.StatId).ToHashSet();
        return [.. current.Where(value => !changedIds.Contains(value.StatId)), .. changes];
    }
}
