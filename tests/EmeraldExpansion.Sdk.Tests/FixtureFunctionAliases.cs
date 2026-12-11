using System.Text.Json.Nodes;

namespace EmeraldExpansion.Sdk.Tests;

/// <summary>Distinct synthetic assemblies must not share the mod runtime's process-wide canonical hook slot.</summary>
internal static class FixtureFunctionAliases
{
    public static string Prefix(string fixture) => fixture.Replace('-', '_') + "_";

    public static void Add(JsonObject root, string fixture, IEnumerable<string> functions)
    {
        var aliases = root["functionAliases"] as JsonObject;
        if (aliases is null)
        {
            aliases = new JsonObject { ["formatVersion"] = 1, ["entries"] = new JsonObject() };
            root["functionAliases"] = aliases;
        }
        var entries = aliases["entries"]!.AsObject();
        foreach (string name in functions)
        {
            // Negative-control descriptors deliberately omit a required function.
            if (root["functions"]![name] is null) continue;
            entries[name] = new JsonObject
            {
                ["generatedName"] = Prefix(fixture) + name,
                ["sourceName"] = name,
                ["sourceUnit"] = "tests/" + fixture + ".c",
            };
        }
    }
}
