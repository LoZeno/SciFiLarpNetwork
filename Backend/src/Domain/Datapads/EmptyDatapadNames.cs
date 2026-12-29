using System.Globalization;
using SciFiLarpNetwork.Backend.Domain.Skills;

namespace SciFiLarpNetwork.Backend.Domain.Datapads;

/// <summary>Names the datapads made at a workbench after their item, with a number: “Empty datapad 1” (SPEC-72).</summary>
public static class EmptyDatapadNames
{
    /// <summary>The item's name with <paramref name="number"/>, shortened so that the whole fits in a datapad name.</summary>
    public static string Numbered(string itemName, int number)
    {
        var suffix = $" {number.ToString(CultureInfo.InvariantCulture)}";
        return Shorten(itemName.Trim(), CatalogNames.MaximumLength - suffix.Length) + suffix;
    }

    private static string Shorten(string name, int maximumLength)
    {
        if (name.Length <= maximumLength)
        {
            return name;
        }

        var splitsAPair = char.IsLowSurrogate(name[maximumLength]) && char.IsHighSurrogate(name[maximumLength - 1]);
        return name[..(splitsAPair ? maximumLength - 1 : maximumLength)].TrimEnd();
    }
}
