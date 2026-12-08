using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.CharacterCategories;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterTypeEvents;
using SciFiLarpNetwork.Backend.Domain.Events.SpeciesEvents;
using SciFiLarpNetwork.Backend.Infrastructure.CharacterCategories.CharacterCategoryDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.CharacterCategories;

public partial class CharacterCategoryProjection : SingleStreamProjection<CharacterCategoryDocument, Guid>
{
    public CharacterCategoryProjection()
    {
        IncludeType<SpeciesCreated>();
        IncludeType<SpeciesDetailsChanged>();
        IncludeType<SpeciesArchived>();
        IncludeType<SpeciesUnarchived>();
        IncludeType<CharacterTypeCreated>();
        IncludeType<CharacterTypeDetailsChanged>();
        IncludeType<CharacterTypeArchived>();
        IncludeType<CharacterTypeUnarchived>();
    }

    public override CharacterCategoryDocument? Evolve(CharacterCategoryDocument? snapshot, Guid id, IEvent e) =>
        e.Data switch
        {
            SpeciesCreated created => new CharacterCategoryDocument(created.SpeciesId, CharacterCategoryList.Species,
                created.Name, created.NormalizedName, TalentLimit: null, BaselineTalentId: null, created.BaselineSkills,
                IsArchived: false),
            CharacterTypeCreated created => new CharacterCategoryDocument(created.CharacterTypeId,
                CharacterCategoryList.CharacterType, created.Name, created.NormalizedName, created.TalentLimit,
                created.BaselineTalentId, BaselineSkills: [], IsArchived: false),
            SpeciesDetailsChanged changed when snapshot is not null => snapshot with
            {
                Name = changed.Name,
                NormalizedName = changed.NormalizedName,
                BaselineSkills = changed.BaselineSkills
            },
            CharacterTypeDetailsChanged changed when snapshot is not null => snapshot with
            {
                Name = changed.Name,
                NormalizedName = changed.NormalizedName,
                TalentLimit = changed.TalentLimit,
                BaselineTalentId = changed.BaselineTalentId
            },
            SpeciesArchived or CharacterTypeArchived when snapshot is not null => snapshot with { IsArchived = true },
            SpeciesUnarchived or CharacterTypeUnarchived when snapshot is not null => snapshot with { IsArchived = false },
            _ => snapshot
        };
}
