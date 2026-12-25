namespace SciFiLarpNetwork.Backend.Domain.Items;

/// <summary>Rules for the level a character needs at a workbench to make an item or a substance with a recipe.</summary>
public static class RecipeLevels
{
    public const int Maximum = 99;

    /// <summary>A recipe level is a whole number from 0 (anyone with access) to 99.</summary>
    public static bool IsValid(int recipeLevel) => recipeLevel is >= 0 and <= Maximum;

    /// <summary>The level to store: always 0 for something without a recipe, because nobody can make it.</summary>
    public static int ForRecipe(int recipeLevel, bool hasRecipe) => hasRecipe ? recipeLevel : 0;
}
