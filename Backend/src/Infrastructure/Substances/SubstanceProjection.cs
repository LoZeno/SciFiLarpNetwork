using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.Events.SubstanceEvents;
using SciFiLarpNetwork.Backend.Domain.Items;
using SciFiLarpNetwork.Backend.Infrastructure.Items;
using SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Substances;

public partial class SubstanceProjection : SingleStreamProjection<SubstanceDocument, Guid>
{
    public SubstanceProjection()
    {
        IncludeType<SubstanceCreated>();
        IncludeType<SubstanceDetailsChanged>();
        IncludeType<SubstanceRecipeChanged>();
        IncludeType<SubstanceImageSet>();
        IncludeType<SubstanceImageRemoved>();
        IncludeType<SubstanceArchived>();
        IncludeType<SubstanceUnarchived>();
    }

    public override SubstanceDocument? Evolve(SubstanceDocument? snapshot, Guid id, IEvent e) =>
        e.Data switch
        {
            SubstanceCreated created => new SubstanceDocument(
                created.SubstanceId,
                created.Name,
                created.NormalizedName,
                created.SubstanceTypeId,
                created.Role,
                created.RarityId,
                created.Description,
                created.Effect,
                created.Cost,
                created.ExpiresOn,
                created.UseMode,
                created.Efficacy,
                [.. created.Ingredients],
                created.RecipeKey,
                created.RecipeLevel,
                ItemSearch.Text(created.Name, created.Description, created.Effect),
                ImageId: null,
                IsArchived: false),
            SubstanceDetailsChanged changed when snapshot is not null => snapshot with
            {
                Name = changed.Name,
                NormalizedName = changed.NormalizedName,
                SubstanceTypeId = changed.SubstanceTypeId,
                RarityId = changed.RarityId,
                Description = changed.Description,
                Effect = changed.Effect,
                Cost = changed.Cost,
                ExpiresOn = changed.ExpiresOn,
                UseMode = changed.UseMode,
                Efficacy = changed.Efficacy,
                RecipeLevel = changed.RecipeLevel,
                SearchText = ItemSearch.Text(changed.Name, changed.Description, changed.Effect)
            },
            SubstanceRecipeChanged changed when snapshot is not null => snapshot with
            {
                Ingredients = [.. changed.Ingredients],
                RecipeKey = changed.RecipeKey,
                RecipeLevel = RecipeLevels.ForRecipe(snapshot.RecipeLevel, changed.Ingredients.Length > 0)
            },
            SubstanceImageSet set when snapshot is not null => snapshot with { ImageId = set.ImageId },
            SubstanceImageRemoved when snapshot is not null => snapshot with { ImageId = null },
            SubstanceArchived when snapshot is not null => snapshot with { IsArchived = true },
            SubstanceUnarchived when snapshot is not null => snapshot with { IsArchived = false },
            _ => snapshot
        };
}
