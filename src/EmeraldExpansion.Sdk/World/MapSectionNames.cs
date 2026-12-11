using System.Collections.Frozen;
using System.Globalization;
using EmeraldExpansion.Sdk.Layout;

namespace EmeraldExpansion.Sdk.World;

/// <summary>
/// A map section's <c>MAPSEC_</c> name, as the running build's layout gives it: the <c>mapSections</c> id table first,
/// then the layout's own <c>MAPSEC_</c> constants.
/// </summary>
internal static class MapSectionNames
{
    /// <summary>The name of a map section, or its id as text if the layout has no name for it.</summary>
    /// <param name="layout">The running build's layout.</param>
    /// <param name="mapSection">The section's id (<c>MAPSEC_</c>).</param>
    /// <param name="cache">The caller's cache of the constants' names, built on first use.</param>
    public static string Name(SdkLayout layout, int mapSection, ref FrozenDictionary<int, string>? cache)
    {
        if (layout.Ids.Tables.TryGetValue("mapSections", out var table) && table.NameOf(mapSection) is { } tableName)
        {
            return tableName;
        }

        cache ??= Build(layout);
        return cache.TryGetValue(mapSection, out string? name)
            ? name
            : mapSection.ToString(CultureInfo.InvariantCulture);
    }

    private static FrozenDictionary<int, string> Build(SdkLayout layout)
    {
        var names = new Dictionary<int, string>();
        foreach (var (key, value) in layout.Constants)
        {
            if (key.StartsWith("MAPSEC_", StringComparison.Ordinal)
                && key != "MAPSEC_COUNT"
                && value >= int.MinValue && value <= int.MaxValue)
            {
                names.TryAdd((int)value, key);
            }
        }

        return names.ToFrozenDictionary();
    }
}
