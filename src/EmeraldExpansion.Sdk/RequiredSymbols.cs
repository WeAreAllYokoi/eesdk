using EmeraldExpansion.Sdk.Layout;

namespace EmeraldExpansion.Sdk;

/// <summary>
/// Every game function and data symbol the SDK's features use, derived from <see cref="Capabilities.All"/> (the features'
/// own requirements, checked when a feature is first used). Tests build synthetic games with exactly these names.
/// </summary>
internal static class RequiredSymbols
{
    /// <summary>Functions the SDK hooks or calls.</summary>
    public static IReadOnlyList<string> Functions { get; } =
        [.. Capabilities.All.SelectMany(c => c.Requirements.Functions.Select(FunctionName)).Concat(["FlagToggle"]).Distinct(StringComparer.Ordinal)];

    /// <summary>Functions whose address the SDK uses (compared with game state, or set as a callback), so synthetic test games need a function-table entry for them.</summary>
    public static IReadOnlyList<string> FunctionAddresses { get; } = ["CB2_Overworld", "CB2_WhiteOut"];

    /// <summary>Every data symbol the SDK reads: the layout's tables and the capabilities' symbols.</summary>
    public static IEnumerable<string> Data(SdkLayout layout) => layout.Tables.Keys.Order(StringComparer.Ordinal)
        .Concat(Capabilities.All.SelectMany(c => c.Requirements.Symbols).Where(s => !Functions.Contains(s)))
        .Distinct(StringComparer.Ordinal);

    // A function requirement's name: the text before its pinned prototype, if any (Name(u16)->u8)
    private static string FunctionName(string requirement) => requirement.Split('(', 2)[0].Trim();
}
