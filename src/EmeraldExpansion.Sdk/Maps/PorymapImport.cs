using System.Globalization;
using System.Text.Json;
using ADMG101.ModApi.Content;

namespace EmeraldExpansion.Sdk.Maps;

/// <summary>
/// A map in Porymap's files, the decomp's own formats: a <c>map.json</c> (<c>id</c>, <c>layout</c>, <c>music</c>,
/// <c>region_map_section</c>, <c>weather</c>, <c>map_type</c>, the flags, <c>connections</c>, <c>object_events</c>, <c>warp_events</c>,
/// <c>coord_events</c>, <c>bg_events</c>) and its layout's entry in <c>layouts.json</c> (<c>width</c>, <c>height</c>, the tilesets and the
/// border and block data files, paths relative to <see cref="ProjectRoot"/>).
/// References resolve as the build resolves them: <c>MAP_</c>, <c>LAYOUT_</c>, <c>MAPSEC_</c> and the other names to the build's
/// values, the <c>MAP_</c> ids of maps imported by the same mod (<see cref="SiblingMaps"/>) to their keys, and script labels to the
/// mod's scripts of that name, or the game's own scripts.
/// </summary>
public sealed record PorymapImport
{
    /// <summary>The project folder the layout's file paths are relative to (the folder with <c>data/</c>).</summary>
    public required string ProjectRoot { get; init; }

    /// <summary>The map's <c>map.json</c>.</summary>
    public required string MapJson { get; init; }

    /// <summary>The <c>layouts.json</c> with the map's layout; <c>data/layouts/layouts.json</c> under <see cref="ProjectRoot"/> if null.</summary>
    public string? LayoutsJson { get; init; }

    /// <summary>The key name of the added map; the <c>map.json</c>'s <c>name</c> in lower case with dashes if null.</summary>
    public string? Name { get; init; }

    /// <summary>
    /// Whether a layout the build already has (a <c>LAYOUT_</c> name it knows) is shared rather than read from the files. False reads
    /// the files even for a base layout's name, so an edited copy of a base map imports as its own layout.
    /// </summary>
    public bool ShareBaseLayouts { get; init; }

    /// <summary>The <c>MAP_</c> ids of other maps this mod imports, by the key name each was imported as.</summary>
    public IReadOnlyDictionary<string, string> SiblingMaps { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);

    internal sealed record Plan(string Name, Action<MapBuilder> Apply);

    internal Plan Read(ExpansionGame game, string modId)
    {
        using var mapDocument = JsonDocument.Parse(File.ReadAllBytes(MapJson));
        var map = mapDocument.RootElement.Clone();  // the builder applies it after the documents are disposed
        string id = Text(map, "id");
        string name = Name ?? Slug(Text(map, "name"));
        string layoutsPath = LayoutsJson ?? Path.Combine(ProjectRoot, "data", "layouts", "layouts.json");
        using var layoutsDocument = JsonDocument.Parse(File.ReadAllBytes(layoutsPath));
        string layoutId = Text(map, "layout");
        var layout = layoutsDocument.RootElement.GetProperty("layouts").EnumerateArray()
            .FirstOrDefault(l => l.TryGetProperty("id", out var lid) && lid.GetString() == layoutId).Clone();
        if (layout.ValueKind != JsonValueKind.Object) throw new InvalidDataException($"{MapJson}: layout {layoutId} is not in {layoutsPath}.");
        bool shared = ShareBaseLayouts && game.Layout.Descriptor.TryGetNamedValue(layoutId, out _);
        int width = Int(layout, "width"), height = Int(layout, "height");
        ushort[]? blocks = null, border = null;
        int borderWidth = 2, borderHeight = 2;
        if (!shared)
        {
            blocks = Halves(Path.Combine(ProjectRoot, Text(layout, "blockdata_filepath")), width * height, "blocks");
            if (layout.TryGetProperty("border_width", out var bw)) borderWidth = Number(bw);
            if (layout.TryGetProperty("border_height", out var bh)) borderHeight = Number(bh);
            border = Halves(Path.Combine(ProjectRoot, Text(layout, "border_filepath")), borderWidth * borderHeight, "border");
        }

        var siblings = SiblingMaps.ToDictionary(s => s.Value, s => new ContentKey(modId, s.Key), StringComparer.Ordinal);
        siblings[id] = new ContentKey(modId, name);
        ContentRef MapRef(string target) => siblings.TryGetValue(target, out var key) ? ContentRef.Added(key) : ContentRef.Base(target);
        bool frlg = layout.TryGetProperty("layout_version", out var version) && version.GetString() == "firered";
        var scripts = Scripts.ScriptRegistry.Current;
        MapScript Script(string label) => new(IsNone(label) ? throw new InvalidDataException($"{MapJson}: an event has no script.") : label);
        string Flag(JsonElement e, string field) => e.TryGetProperty(field, out var f) ? Value(f) : "0";

        void Apply(MapBuilder builder)
        {
            // Only a shared base layout reads no blocks or border
            if (blocks is null || border is null) builder.SharedLayout(ContentRef.Base(layoutId));
            else builder.Size(width, height).Tilesets(Text(layout, "primary_tileset"), Text(layout, "secondary_tileset"), frlg)
                .Blocks(blocks).Border(borderWidth, borderHeight, border);
            builder.Music(Text(map, "music")).Weather(Text(map, "weather")).Type(Text(map, "map_type"))
                .Flags(Bool(map, "allow_cycling", true), Bool(map, "allow_escaping", false), Bool(map, "allow_running", true), Bool(map, "show_map_name", true), Bool(map, "requires_flash", false));
            if (map.TryGetProperty("battle_scene", out var scene)) builder.BattleScene(scene.RequiredString());
            if (map.TryGetProperty("floor_number", out var floor)) builder.Floor(Number(floor));
            if (map.TryGetProperty("region_map_section", out var section)) builder.Section(ContentRef.Base(section.RequiredString()));
            foreach (var c in Array(map, "connections"))
            {
                var direction = Text(c, "direction") switch
                {
                    "up" => ConnectionDirection.North, "down" => ConnectionDirection.South, "left" => ConnectionDirection.West, "right" => ConnectionDirection.East,
                    "dive" => ConnectionDirection.Dive, "emerge" => ConnectionDirection.Emerge, var other => throw new InvalidDataException($"{MapJson}: connection direction {other}."),
                };
                builder.Connect(direction, Number(c.GetProperty("offset")), MapRef(Text(c, "map")));
            }

            int index = 0;
            foreach (var o in Array(map, "object_events"))
            {
                index++;
                if (o.TryGetProperty("type", out var type) && type.GetString() != "object")
                    throw new InvalidDataException($"{MapJson}: object {index} is a {type.GetString()}; only objects (not clones) import.");
                string flag = Flag(o, "flag");
                string script = o.TryGetProperty("script", out var s) ? s.GetString() ?? "0" : "0";
                builder.Object(new MapObject
                {
                    LocalId = index, Graphics = ContentRef.Base(Text(o, "graphics_id")), X = Int(o, "x"), Y = Int(o, "y"), Elevation = Int(o, "elevation"),
                    MovementType = Text(o, "movement_type"), RangeX = Int(o, "movement_range_x"), RangeY = Int(o, "movement_range_y"),
                    TrainerType = Text(o, "trainer_type"), SightOrBerryTree = Int(o, "trainer_sight_or_berry_tree_id"),
                    Script = IsNone(script) ? (MapScript?)null : Script(script), HideFlag = IsNone(flag) ? null : flag,
                });
            }

            foreach (var w in Array(map, "warp_events"))
                builder.Warp(Int(w, "x"), Int(w, "y"), MapRef(Text(w, "dest_map")), Int(w, "dest_warp_id"), Int(w, "elevation"));
            foreach (var c in Array(map, "coord_events"))
            {
                if (Text(c, "type") != "trigger") throw new InvalidDataException($"{MapJson}: a {Text(c, "type")} coordinate event at ({Int(c, "x")}, {Int(c, "y")}); only triggers import.");
                builder.Trigger(Int(c, "x"), Int(c, "y"), Text(c, "var"), Int(c, "var_value"), Script(Text(c, "script")), Int(c, "elevation"));
            }

            foreach (var b in Array(map, "bg_events"))
            {
                if (Text(b, "type") != "sign") throw new InvalidDataException($"{MapJson}: a {Text(b, "type")} background event at ({Int(b, "x")}, {Int(b, "y")}); only signs import.");
                builder.Sign(Int(b, "x"), Int(b, "y"), Script(Text(b, "script")), Int(b, "elevation"), Text(b, "player_facing_dir"));
            }
        }

        _ = scripts;
        return new Plan(name, Apply);
    }

    // Porymap writes "0", "0x0" or NULL for no script and no flag
    private static bool IsNone(string value) => value is "" or "0" or "0x0" or "NULL";

    private static string Slug(string name)
    {
        var text = new System.Text.StringBuilder();
        for (int i = 0; i < name.Length; i++)
        {
            char c = name[i];
            if (char.IsUpper(c) && i > 0 && !char.IsUpper(name[i - 1])) text.Append('-');
            text.Append(char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : '-');
        }

        return text.ToString();
    }

    private ushort[] Halves(string path, int count, string what)
    {
        byte[] bytes = File.ReadAllBytes(path);
        if (bytes.Length != count * 2) throw new InvalidDataException($"{MapJson}: {path} is {bytes.Length} bytes; the layout's {what} are {count} blocks ({count * 2} bytes).");
        var values = new ushort[count];
        for (int i = 0; i < count; i++) values[i] = (ushort)(bytes[i * 2] | bytes[i * 2 + 1] << 8);
        return values;
    }

    private static IEnumerable<JsonElement> Array(JsonElement e, string field) =>
        e.TryGetProperty(field, out var a) && a.ValueKind == JsonValueKind.Array ? a.EnumerateArray() : [];

    private string Text(JsonElement e, string field) => e.TryGetProperty(field, out var v) ? Value(v) : throw new InvalidDataException($"{MapJson}: no {field}.");

    private static string Value(JsonElement v) => v.ValueKind == JsonValueKind.String ? v.RequiredString() : v.GetRawText();

    private int Int(JsonElement e, string field) => e.TryGetProperty(field, out var v) ? Number(v) : 0;

    private static int Number(JsonElement v) => v.ValueKind == JsonValueKind.Number ? v.GetInt32()
        : int.TryParse(v.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n
        : v.GetString() is { } s && s.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? int.Parse(s[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture)
        : throw new InvalidDataException($"{v.GetRawText()} is not a number.");

    private static bool Bool(JsonElement e, string field, bool fallback) => e.TryGetProperty(field, out var v) ? v.ValueKind == JsonValueKind.True : fallback;
}
