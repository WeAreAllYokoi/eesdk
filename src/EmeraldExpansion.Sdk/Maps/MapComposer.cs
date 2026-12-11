using System.Buffers.Binary;
using EmeraldExpansion.Sdk.Content;
using EmeraldExpansion.Sdk.Scripts;
using ADMG101.ModApi.Content;
using ADMG101.ModApi.Descriptors;
using ADMG101.ModApi.Resources;

namespace EmeraldExpansion.Sdk.Maps;

/// <summary>A map composition problem that is not fatal: a seam between maps with different primary tilesets, for one.</summary>
/// <param name="Map">The map, by key or name.</param>
/// <param name="Message">What is wrong.</param>
public sealed record MapWarning(string Map, string Message);

/// <summary>A change to a base map two mods made: the change of the mod higher in the player's list is kept.</summary>
public sealed record MapConflict(string Map, string Part, string Kept, string Refused);

/// <summary>A place that leads to a map: a warp, a connection, a heal location, a Fly destination.</summary>
/// <param name="From">The map, section or heal location the reference is in.</param>
/// <param name="Kind">warp, connection, heal location, fly.</param>
/// <param name="Detail">Which one (its index, side or ID).</param>
public sealed record MapReference(string From, string Kind, string Detail)
{
    /// <inheritdoc/>
    public override string ToString() => $"{Kind} {Detail} of {From}";
}

/// <summary>What composing the mods' maps did.</summary>
public sealed class MapComposition
{
    /// <summary>Every added map's ID, by key.</summary>
    public required IReadOnlyDictionary<ContentKey, MapId> Maps { get; init; }

    /// <summary>The address of every added map's header in native memory, by ID.</summary>
    public required IReadOnlyDictionary<uint, uint> Headers { get; init; }

    /// <summary>Every added layout's address, by layout ID.</summary>
    public required IReadOnlyDictionary<uint, uint> Layouts { get; init; }

    /// <summary>Every added tileset's address, by key.</summary>
    public required IReadOnlyDictionary<ContentKey, uint> Tilesets { get; init; }

    /// <summary>Every added object-event graphics' ID, by key.</summary>
    public required IReadOnlyDictionary<ContentKey, uint> ObjectGraphics { get; init; }

    /// <summary>The base maps mods patched, by ID.</summary>
    public required IReadOnlySet<uint> Patched { get; init; }

    /// <summary>The base maps mods removed, by ID.</summary>
    public required IReadOnlySet<uint> Removed { get; init; }

    /// <summary>Where each added map's default arrival is.</summary>
    public required IReadOnlyDictionary<uint, (int X, int Y)> Arrivals { get; init; }

    /// <summary>Problems that did not stop composition.</summary>
    public required IReadOnlyList<MapWarning> Warnings { get; init; }

    /// <summary>Changes to base maps the conflict ledger refused.</summary>
    public required IReadOnlyList<MapConflict> Conflicts { get; init; }
}

/// <summary>
/// Composes every mod's maps and map graphics as the game starts, after the content registry has given their IDs and the
/// script registry has placed the scripts they run: tilesets, object-event graphics, layouts, events, connections, map scripts and
/// headers in native memory; base-map patches written into the base headers; removed base maps checked for references; the
/// added-maps, added-layouts and added-graphics tables moved to their composed rows. Nothing changes after that.
/// </summary>
internal sealed class MapComposer
{
    private const string Owner = "platform:maps";
    private static MapComposer? s_current;

    private readonly IContentRegistry _registry;
    private readonly ExpansionGame _game;
    private readonly GameApiDescriptor _descriptor;
    private readonly List<(string Mod, MapBuilder Map)> _maps = [];
    private readonly List<(string Mod, MapPatch Patch)> _patches = [];
    private readonly List<(string Mod, ContentRef Map)> _removals = [];
    private readonly Dictionary<ContentKey, TilesetBuilder> _tilesets = [];
    private readonly List<(string Mod, ObjectGraphicsBuilder Graphics)> _graphics = [];

    private MapComposer(IContentRegistry registry, ExpansionGame game)
    {
        _registry = registry;
        _game = game;
        _descriptor = game.Layout.Descriptor;
    }

    /// <summary>What the last composition did, or null before it.</summary>
    public static MapComposition? Composition => s_current?.Result;

    /// <summary>The running game's composer, without making one: for reads after composition.</summary>
    internal static MapComposer? Current => s_current;

    public MapComposition? Result { get; private set; }

    internal IReadOnlyList<(string Mod, MapPatch Patch)> Patches => _patches;

    /// <summary>The composer of the running game's registry, subscribed to compose as the relocations freeze (after the registries the host installed).</summary>
    public static MapComposer For(ExpansionGame game)
    {
        var registry = SdkHost.Registry ?? throw new NotSupportedException($"{game.Surface.Description} has no content registries; maps can be added only to a registry-capable build.");
        if (!ExpansionContent.HasMapContent(game.Layout.Descriptor))
            throw new NotSupportedException($"{game.Layout.Identity.GameId} has no maps as content.");
        // Declarations after composition would be kept and never read, so they are refused whether or not a composer exists
        if (Guest.Machine.Relocations.IsFrozen) throw new InvalidOperationException("The game's content is composed; declare maps while your mod loads.");
        if (s_current?._registry != registry)
        {
            s_current = new MapComposer(registry, game);
            Guest.Machine.Relocations.Freezing += s_current.Compose;
        }

        return s_current;
    }

    /// <summary>Forgets the running composer, for tests.</summary>
    public static void Reset() => s_current = null;

    public void AddMap(string mod, MapBuilder map) => _maps.Add((mod, map));

    public void AddPatch(string mod, MapPatch patch) => _patches.Add((mod, patch));

    public void AddRemoval(string mod, ContentRef map) => _removals.Add((mod, map));

    public void AddTileset(TilesetBuilder tileset)
    {
        if (!_tilesets.TryAdd(tileset.Key, tileset)) throw new InvalidOperationException($"Tileset {tileset.Key} is added twice.");
    }

    public void AddGraphics(string mod, ObjectGraphicsBuilder graphics) => _graphics.Add((mod, graphics));

    // ---------------------------------------------------------------------------------------------------------------------------
    // Composition

    // One mod's structs, written through the registry: references resolve there and placed data is the mod's
    private readonly record struct Context(IContentRegistry Registry, string ModId)
    {
        public IRowWriter Writer(StructLayout layout, byte[] row) => Registry.CreateWriter(layout, row, ModId);
    }

    private static uint Place(ReadOnlySpan<byte> data, string owner, int alignment = 4)
    {
        uint address = Guest.Machine.NativeMemory.Allocate(Math.Max(1, data.Length), owner, alignment);
        if (!Guest.Machine.NativeMemory.TryGetSpan(address, data.Length, out var span)) throw new InvalidOperationException($"Native memory at 0x{address:X8} is not mapped.");
        data.CopyTo(span);
        return address;
    }

    private StructLayout Struct(string name) => _descriptor.Struct(name);

    private uint Constant(string name) => checked((uint)_descriptor.Constant(name));

    private long Named(string name, string what) => _descriptor.TryGetNamedValue(name, out long value) ? value
        : throw new KeyNotFoundException($"The build has no {what} named {name}.");

    // A reference with neither a key nor an ID is a base-game name; only a default ContentRef has none
    private long Named(ContentRef reference, string what) => reference.BaseName is { } name ? Named(name, what)
        : throw new KeyNotFoundException($"An empty reference names no {what}.");

    private ScriptEncoding Encoding => ScriptRegistry.Current?.Encoding ?? ScriptEncoding.For(_game.Layout);

    // The mod whose added map is being built: a label without "mod-id:" is that mod's script of the name if it defines one (a Porymap
    // map's script labels), else the game's own script
    private string? _currentMod;

    private uint ScriptAddress(MapScript script, string owner)
    {
        if (!script.IsModScript && _currentMod is { } mod && ScriptRegistry.Current?.Composition?.Placed.TryGetValue(new ContentKey(mod, script.Name), out uint own) == true)
            return own;
        if (script.IsModScript)
        {
            var registry = ScriptRegistry.Current ?? throw new InvalidOperationException($"{owner} runs script {script}, and this host places no mod scripts.");
            return registry.AddressOf(ContentKey.Parse(script.Name));
        }

        return _game.Symbols.TryGetAddress(script.Name, out uint address) ? address
            : throw new KeyNotFoundException($"{owner} runs script {script}: no mod script (mod-id:name) and no game script label of that name.");
    }

    private uint MapIdOf(ContentRef map) => _registry.Resolve(ExpansionContent.Maps, map);

    private string NameOf(uint map) =>
        _keyOf.TryGetValue(map, out var key) ? key.ToString() : _game.Ids.Maps.NameOf(new MapId(map)) ?? $"map 0x{map:X}";

    private readonly Dictionary<uint, ContentKey> _keyOf = [];
    private readonly List<MapWarning> _warnings = [];
    private readonly List<MapConflict> _conflicts = [];

    // Every map's final connections and warp count, base and added, for the mirror and warp checks
    private readonly Dictionary<uint, List<(ConnectionDirection Direction, int Offset, uint Map)>> _connections = [];
    private readonly Dictionary<uint, List<(int X, int Y, uint Map, int Warp)>> _warps = [];
    private readonly Dictionary<uint, uint> _primaryTilesets = [];
    private readonly HashSet<(uint Map, ConnectionDirection Direction)> _changedConnections = [];

    internal void Compose()
    {
        if (Result is not null) return;
        var report = _registry.Report ?? throw new InvalidOperationException("Maps compose after the content registry; it has not composed.");
        var loaded = SdkHost.Mod.LoadedMods.Select(m => m.Manifest.Id).ToHashSet(StringComparer.Ordinal);
        bool Loaded(string mod) => loaded.Count == 0 || loaded.Contains(mod) || _registry.ModIds.Contains(mod);

        // 1. Tilesets and object-event graphics: the rows maps and objects point at
        var tilesets = new Dictionary<ContentKey, uint>();
        var tilesetCounts = new Dictionary<uint, (int Tiles, int Metatiles, bool Secondary)>();
        foreach (var tileset in _tilesets.Values.Where(t => Loaded(t.Key.ModId)).OrderBy(t => t.Key.ToString(), StringComparer.Ordinal))
        {
            var (address, counts) = BuildTileset(tileset);
            tilesets[tileset.Key] = address;
            tilesetCounts[address] = counts;
        }

        var graphics = new Dictionary<ContentKey, uint>();
        var graphicsRows = new Dictionary<uint, uint>();
        foreach (var (mod, builder) in _graphics.Where(g => Loaded(g.Mod)))
        {
            uint id = _registry.Resolve(ExpansionContent.ObjectEventGraphics, ContentRef.Added(builder.Key));
            graphics[builder.Key] = id;
            graphicsRows[id] = BuildGraphics(mod, builder);
        }

        PublishPointers("gADMG_AddedObjectEventGraphics", ExpansionContent.ObjectEventGraphics, report, graphicsRows);

        // 2. Added maps: IDs, then layouts and headers (references between added maps resolve through the registry)
        var mapIds = new Dictionary<ContentKey, MapId>();
        foreach (var (_, map) in _maps.Where(m => Loaded(m.Mod)))
        {
            uint id = MapIdOf(ContentRef.Added(map.Key));
            mapIds[map.Key] = new MapId(id);
            _keyOf[id] = map.Key;
        }

        var headers = new Dictionary<uint, uint>();
        var layouts = new Dictionary<uint, uint>();
        var arrivals = new Dictionary<uint, (int, int)>();
        var added = _maps.Where(m => Loaded(m.Mod)).ToList();
        foreach (var (mod, map) in added)
        {
            var (layoutId, layoutAddress) = BuildLayout(mod, map, tilesets, tilesetCounts);
            if (layoutAddress != 0) layouts[layoutId] = layoutAddress;
        }

        foreach (var (mod, map) in added)
        {
            uint id = mapIds[map.Key].Value;
            uint layoutId = map.SharedLayoutRef is { } shared ? LayoutIdOf(shared) : _registry.Resolve(ExpansionContent.Layouts, ContentRef.Added(map.Key));
            uint layoutAddress = LayoutAddress(layoutId, layouts);
            headers[id] = BuildHeader(mod, map, id, layoutId, layoutAddress);
            arrivals[id] = map.Arrival ?? (map.Warps.Count > 0 ? (map.Warps[0].X, map.Warps[0].Y) : (LayoutWidth(layoutAddress) / 2, LayoutHeight(layoutAddress) / 2));
        }

        // 3. Base maps: patches in composition order, under the conflict ledger
        _currentMod = null;
        var patched = ApplyPatches(report);

        // 4. Every base map's connections and warps, for the checks
        foreach (var (name, value) in _game.Ids.Maps)
        {
            uint id = value.Value;
            if (id == Constant("MAP_UNDEFINED") || headers.ContainsKey(id) || _connections.ContainsKey(id) || (id >> 8) >= Constant("MAP_GROUPS_COUNT")) continue;
            ReadBaseMap(id, BaseHeaderAddress(id));
        }

        CheckConnections();
        CheckWarps();

        // 5. Removals: refused while anything still leads to the map
        var removed = new HashSet<uint>();
        foreach (var (mod, map) in _removals.Where(r => Loaded(r.Mod)))
        {
            uint id = MapIdOf(map);
            if (id >= Constant("FIRST_ADDED_MAP")) throw new InvalidOperationException($"{mod} removes {map}, which is an added map; a mod removes its own maps by not adding them.");
            var references = ReferencesTo(id, removed).ToList();
            if (references.Count > 0)
                throw new InvalidOperationException($"{mod} removes {NameOf(id)}, but {references.Count} references still lead there: "
                    + string.Join("; ", references.Take(12)) + (references.Count > 12 ? "; ..." : "") + ". Patch them to lead elsewhere first.");
            removed.Add(id);
        }

        // 6. Publish: the added-layouts and added-maps tables
        PublishPointers("gADMG_AddedLayouts", ExpansionContent.Layouts, report, layouts);
        PublishPointers("gADMG_AddedMaps", ExpansionContent.Maps, report, headers);

        Result = new MapComposition
        {
            Maps = mapIds, Headers = headers, Layouts = layouts, Tilesets = tilesets, ObjectGraphics = graphics, Patched = patched, Removed = removed,
            Arrivals = arrivals, Warnings = _warnings, Conflicts = _conflicts,
        };

        if (mapIds.Count + patched.Count + removed.Count + tilesets.Count + graphics.Count > 0)
            Console.Error.WriteLine($"[maps] Composed {mapIds.Count} added maps, {patched.Count} patched and {removed.Count} removed base maps, {tilesets.Count} tilesets, "
                + $"{graphics.Count} object graphics; {_warnings.Count} warnings, {_conflicts.Count} conflicts.");
        foreach (var warning in _warnings) Console.Error.WriteLine($"[maps] {warning.Map}: {warning.Message}");
        foreach (var conflict in _conflicts)
            Console.Error.WriteLine($"[maps] Conflict: {conflict.Refused} also changed {conflict.Part} of {conflict.Map}, which {conflict.Kept} changed first; {conflict.Kept}'s change stays.");
    }

    private void PublishPointers(string symbol, string kind, CompositionReport report, Dictionary<uint, uint> rows)
    {
        uint count = report.Counts.TryGetValue(kind, out uint c) ? c : 0;
        if (count == 0 || !Guest.Machine.Relocations.Contains(symbol)) return;
        uint first = _registry.Kinds[kind].FirstAdded;
        var table = new byte[count * 4];
        foreach (var (id, address) in rows)
        {
            if (id - first >= count) throw new InvalidOperationException($"{kind} {id} is outside the {count} composed rows.");
            BinaryPrimitives.WriteUInt32LittleEndian(table.AsSpan((int)(id - first) * 4), address);
        }

        Guest.Machine.Relocations.Move(symbol, Place(table, Owner), Owner);
    }

    // ---------------------------------------------------------------------------------------------------------------------------
    // Tilesets

    private (uint Address, (int Tiles, int Metatiles, bool Secondary) Counts) BuildTileset(TilesetBuilder t)
    {
        int primaryTiles = (int)Constant("NUM_TILES_IN_PRIMARY"), totalTiles = (int)Constant("NUM_TILES_TOTAL");
        int primaryMetatiles = (int)Constant("NUM_METATILES_IN_PRIMARY"), totalMetatiles = (int)Constant("NUM_METATILES_TOTAL");
        int primaryPals = (int)Constant("NUM_PALS_IN_PRIMARY"), totalPals = (int)Constant("NUM_PALS_TOTAL");
        int tileRegion = t.IsSecondary ? totalTiles - primaryTiles : primaryTiles;
        int metatileRegion = t.IsSecondary ? totalMetatiles - primaryMetatiles : primaryMetatiles;
        string name = $"Tileset {t.Key}";

        byte[] tiles = t.TileBytes ?? (t.TilesResource is { } key ? Resource(key, ADMG101.ModApi.Resources.GbaFormats.Tiles4bpp, name + " tiles")
            : throw new InvalidOperationException($"{name} has no tiles."));
        if (tiles.Length % 32 != 0) throw new InvalidOperationException($"{name}: its tiles are {tiles.Length} bytes, not whole 32-byte 4bpp tiles.");
        if (tiles.Length / 32 > tileRegion)
            throw new InvalidOperationException($"{name} has {tiles.Length / 32} tiles; a {(t.IsSecondary ? "secondary" : "primary")} tileset holds {tileRegion} (NUM_TILES_IN_PRIMARY {primaryTiles} of NUM_TILES_TOTAL {totalTiles}).");
        if (t.Metatiles.Count == 0) throw new InvalidOperationException($"{name} has no metatiles.");
        if (t.Metatiles.Count > metatileRegion)
            throw new InvalidOperationException($"{name} has {t.Metatiles.Count} metatiles; a {(t.IsSecondary ? "secondary" : "primary")} tileset holds {metatileRegion}.");

        // The game copies the whole region to VRAM and reads palettes by slot, so each buffer is the region's full size
        byte[] tileBuffer = new byte[tileRegion * 32];
        tiles.CopyTo(tileBuffer, 0);
        int firstTile = t.IsSecondary ? primaryTiles : 0;
        byte[] metatiles = new byte[metatileRegion * 16];
        byte[] attributes = new byte[metatileRegion * 2];
        for (int i = 0; i < t.Metatiles.Count; i++)
        {
            var (entries, attribute) = t.Metatiles[i];
            for (int e = 0; e < 8; e++)
            {
                // A metatile draws any tile in BG VRAM: its own tileset's, or the other tileset's (a secondary's grass over a primary's path)
                int tile = entries[e] & 0x3FF;
                if (tile >= totalTiles)
                    throw new InvalidOperationException($"{name}: metatile {i} entry {e} draws tile {tile}; BG VRAM holds NUM_TILES_TOTAL ({totalTiles}).");
                if (tile >= firstTile && tile < firstTile + tileRegion && tile >= firstTile + tiles.Length / 32)
                    throw new InvalidOperationException($"{name}: metatile {i} entry {e} draws tile {tile}, past this tileset's {tiles.Length / 32} tiles (from {firstTile}).");
                BinaryPrimitives.WriteUInt16LittleEndian(metatiles.AsSpan(i * 16 + e * 2), entries[e]);
            }

            BinaryPrimitives.WriteUInt16LittleEndian(attributes.AsSpan(i * 2), attribute);
        }

        byte[] palettes = new byte[totalPals * 32];
        foreach (int slot in t.PaletteResources.Keys.Concat(t.PaletteColours.Keys))
        {
            bool inRange = t.IsSecondary ? slot >= primaryPals && slot < totalPals : slot >= 0 && slot < primaryPals;
            if (!inRange)
                throw new InvalidOperationException($"{name}: palette slot {slot} is not a {(t.IsSecondary ? "secondary" : "primary")} tileset's ({(t.IsSecondary ? $"{primaryPals} to {totalPals - 1}" : $"0 to {primaryPals - 1}")}).");
            byte[] colours = t.PaletteResources.TryGetValue(slot, out var paletteKey)
                ? Resource(paletteKey, ADMG101.ModApi.Resources.GbaFormats.Palette, $"{name} palette {slot}")
                : [.. t.PaletteColours[slot].SelectMany(c => new[] { (byte)c, (byte)(c >> 8) })];
            if (colours.Length != 32) throw new InvalidOperationException($"{name}: palette {slot} has {colours.Length / 2} colours, not 16.");
            colours.CopyTo(palettes, slot * 32);
        }

        string owner = "mod:" + t.Key.ModId;
        var layout = Struct("Tileset");
        var row = new byte[layout.Size];
        var writer = new Context(_registry, t.Key.ModId).Writer(layout, row);
        writer.Set("isCompressed", 0).Set("isSecondary", t.IsSecondary ? 1 : 0)
            .SetPointer("tiles", Place(tileBuffer, owner)).SetPointer("palettes", Place(palettes, owner))
            .SetPointer("metatiles", Place(metatiles, owner)).SetPointer("metatileAttributes", Place(attributes, owner))
            .SetPointer("callback", 0);
        return (Place(row, owner), (tiles.Length / 32, t.Metatiles.Count, t.IsSecondary));
    }

    private static byte[] Resource(ModKey key, string format, string member)
    {
        try
        {
            return SdkHost.Mod.Resources.Resolve(key, format).Bytes;
        }
        catch (Exception e) when (e is KeyNotFoundException or NotSupportedException or InvalidDataException)
        {
            throw new InvalidOperationException($"{member}: {e.Message}", e);
        }
    }

    // ---------------------------------------------------------------------------------------------------------------------------
    // Object-event graphics

    private uint BaseGraphicsInfo(uint graphicsId)
    {
        uint table = _game.Symbols.Address("gObjectEventGraphicsInfoPointers");
        if (graphicsId >= Constant("NUM_OBJ_EVENT_GFX")) throw new ArgumentOutOfRangeException(nameof(graphicsId), $"Object graphics {graphicsId} is not a base graphics.");
        return Guest.Memory.Read32(table + graphicsId * 4);
    }

    private uint BuildGraphics(string mod, ObjectGraphicsBuilder g)
    {
        string name = $"Object graphics {g.Key}";
        string like = g.LikeName ?? throw new InvalidOperationException($"{name} names no base graphics to be like (Like).");
        uint baseInfo = BaseGraphicsInfo(checked((uint)Named(like, "object-event graphics")));
        var layout = Struct("ObjectEventGraphicsInfo");
        var row = new byte[layout.Size];
        for (int i = 0; i < row.Length; i++) row[i] = Guest.Memory.Read8(baseInfo + (uint)i);
        int width = BinaryPrimitives.ReadInt16LittleEndian(row.AsSpan(layout["width"].Offset));
        int height = BinaryPrimitives.ReadInt16LittleEndian(row.AsSpan(layout["height"].Offset));
        int frameBytes = width * height / 2;
        byte[] sheet = g.SheetBytes ?? (g.SheetResource is { } key ? Resource(key, ADMG101.ModApi.Resources.GbaFormats.Tiles4bpp, name + " frames")
            : throw new InvalidOperationException($"{name} has no frames."));
        if (frameBytes <= 0 || sheet.Length == 0 || sheet.Length % frameBytes != 0)
            throw new InvalidOperationException($"{name}: its sheet is {sheet.Length} bytes; {like} frames are {width} x {height} ({frameBytes} bytes each), so the sheet must be whole frames.");
        int frames = sheet.Length / frameBytes;
        var context = new Context(_registry, mod);
        string owner = "mod:" + mod;
        uint data = Place(sheet, owner);
        var image = Struct("SpriteFrameImage");
        var images = new byte[image.Size * frames];
        for (int f = 0; f < frames; f++)
        {
            var frame = new byte[image.Size];
            context.Writer(image, frame).SetPointer("data", data + (uint)(f * frameBytes)).Set("size", frameBytes);
            frame.CopyTo(images, f * image.Size);
        }

        uint paletteTag = g.PaletteRef is not { } palette ? BinaryPrimitives.ReadUInt16LittleEndian(row.AsSpan(layout["paletteTag"].Offset))
            : palette.Key is not null ? _registry.Resolve(ExpansionContent.ObjectEventPalettes, palette)
            : palette.Id ?? checked((uint)Named(palette, "object-event palette tag"));
        var writer = context.Writer(layout, row);
        writer.Set("tileTag", Constant("TAG_NONE")).Set("paletteTag", paletteTag).Set("size", frameBytes).Set("compressionMode", 0)
            .SetPointer("images", Place(images, owner));
        if (g.Inanimate is { } inanimate) writer.Set("inanimate", inanimate ? 1 : 0);
        return Place(row, owner);
    }

    // ---------------------------------------------------------------------------------------------------------------------------
    // Layouts and headers

    private uint LayoutIdOf(ContentRef layout) => layout.Key is { } key
        ? _registry.Resolve(ExpansionContent.Layouts, ContentRef.Added(key))
        : layout.Id ?? checked((uint)Named(layout, "layout"));

    private uint LayoutAddress(uint layoutId, Dictionary<uint, uint> added)
    {
        if (layoutId >= Constant("FIRST_ADDED_LAYOUT"))
            return added.TryGetValue(layoutId, out uint address) ? address : throw new KeyNotFoundException($"Layout 0x{layoutId:X} is no layout a loaded mod adds.");
        return Guest.Memory.Read32(_game.Symbols.Address("gMapLayouts") + (layoutId - 1) * 4);
    }

    private int LayoutWidth(uint layout) => (int)Guest.Memory.Read32(layout + (uint)Struct("MapLayout")["width"].Offset);

    private int LayoutHeight(uint layout) => (int)Guest.Memory.Read32(layout + (uint)Struct("MapLayout")["height"].Offset);

    private uint TilesetAddress(string name, bool secondary, Dictionary<ContentKey, uint> added, string map)
    {
        uint address;
        if (name.Contains(':', StringComparison.Ordinal))
        {
            var key = ContentKey.Parse(name);
            if (!added.TryGetValue(key, out address)) throw new KeyNotFoundException($"{map} draws with tileset {key}, which no loaded mod adds.");
        }
        else if (!_game.Symbols.TryGetAddress(name, out address))
        {
            throw new KeyNotFoundException($"{map} draws with tileset {name}, which the build does not have.");
        }

        bool isSecondary = Guest.Memory.Read8(address + (uint)Struct("Tileset")["isSecondary"].Offset) != 0;
        if (isSecondary != secondary)
            throw new InvalidOperationException($"{map}: {name} is a {(isSecondary ? "secondary" : "primary")} tileset, given as its {(secondary ? "secondary" : "primary")} one.");
        return address;
    }

    private (uint Id, uint Address) BuildLayout(string mod, MapBuilder map, Dictionary<ContentKey, uint> tilesets, Dictionary<uint, (int Tiles, int Metatiles, bool Secondary)> counts)
    {
        string name = $"Map {map.Key}";
        if (map.SharedLayoutRef is not null) return (0, 0);
        if (map.BlockData is null) throw new InvalidOperationException($"{name} has no size or blocks, and shares no layout.");
        if (map.PrimaryTileset is null || map.SecondaryTileset is null) throw new InvalidOperationException($"{name} names no tilesets.");
        long cells = (long)(map.Width + Constant("MAP_OFFSET_W")) * (map.Height + Constant("MAP_OFFSET_H"));
        if (cells > Constant("MAX_MAP_DATA_SIZE"))
            throw new InvalidOperationException($"{name} is {map.Width} x {map.Height}; with the border margin the game loads {cells} cells, more than MAX_MAP_DATA_SIZE ({Constant("MAX_MAP_DATA_SIZE")}).");
        uint primary = TilesetAddress(map.PrimaryTileset, false, tilesets, name);
        uint secondary = TilesetAddress(map.SecondaryTileset, true, tilesets, name);
        int primaryMetatiles = (int)Constant(map.IsFrlg ? "NUM_METATILES_IN_PRIMARY_FRLG" : "NUM_METATILES_IN_PRIMARY");
        uint total = Constant("NUM_METATILES_TOTAL");
        var border = map.BorderData ?? Enumerable.Repeat(map.BlockData[0], map.BorderWidth * map.BorderHeight).ToArray();
        foreach (var (block, where) in map.BlockData.Select((b, i) => (b, $"block ({i % map.Width}, {i / map.Width})")).Concat(border.Select((b, i) => (b, $"border block {i}"))))
        {
            int metatile = block & (int)Constant("MAPGRID_METATILE_ID_MASK");
            if (metatile >= total) throw new InvalidOperationException($"{name}: {where} is metatile {metatile}; there are {total}.");
            uint tileset = metatile < primaryMetatiles ? primary : secondary;
            int index = metatile < primaryMetatiles ? metatile : metatile - primaryMetatiles;
            if (counts.TryGetValue(tileset, out var c) && index >= c.Metatiles)
                throw new InvalidOperationException($"{name}: {where} is metatile {metatile}, and its tileset has {c.Metatiles} metatiles there.");
        }

        _primaryTilesets[MapIdOf(ContentRef.Added(map.Key))] = primary;
        string owner = "mod:" + mod;
        var layout = Struct("MapLayout");
        var row = new byte[layout.Size];
        new Context(_registry, mod).Writer(layout, row)
            .Set("width", map.Width).Set("height", map.Height)
            .SetPointer("border", Place(Halves(border), owner)).SetPointer("map", Place(Halves(map.BlockData), owner))
            .SetPointer("primaryTileset", primary).SetPointer("secondaryTileset", secondary)
            .Set("isFrlg", map.IsFrlg ? 1 : 0).Set("borderWidth", map.BorderWidth).Set("borderHeight", map.BorderHeight);
        uint id = _registry.Resolve(ExpansionContent.Layouts, ContentRef.Added(map.Key));
        return (id, Place(row, owner));
    }

    private static byte[] Halves(IReadOnlyList<ushort> values)
    {
        var bytes = new byte[values.Count * 2];
        for (int i = 0; i < values.Count; i++) BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(i * 2), values[i]);
        return bytes;
    }

    private uint BuildHeader(string mod, MapBuilder map, uint id, uint layoutId, uint layoutAddress)
    {
        string name = $"Map {map.Key}";
        _currentMod = mod;
        int width = LayoutWidth(layoutAddress), height = LayoutHeight(layoutAddress);
        if (map.SharedLayoutRef is not null)
            _primaryTilesets[id] = Guest.Memory.Read32(layoutAddress + (uint)Struct("MapLayout")["primaryTileset"].Offset);
        void Inside(int x, int y, string what)
        {
            if (x < 0 || y < 0 || x >= width || y >= height) throw new InvalidOperationException($"{name}: {what} at ({x}, {y}) is outside the {width} x {height} map.");
        }

        var context = new Context(_registry, mod);
        string owner = "mod:" + mod;

        // Events
        if (map.Objects.Count > Constant("OBJECT_EVENT_TEMPLATES_COUNT"))
            throw new InvalidOperationException($"{name} has {map.Objects.Count} objects; a map holds OBJECT_EVENT_TEMPLATES_COUNT ({Constant("OBJECT_EVENT_TEMPLATES_COUNT")}).");
        foreach (var o in map.Objects) Inside(o.X, o.Y, $"object {o.LocalId}");
        foreach (var w in map.Warps) Inside(w.X, w.Y, "a warp");
        foreach (var t in map.Triggers) Inside(t.X, t.Y, "a trigger");
        foreach (var s in map.Signs) Inside(s.X, s.Y, "a sign");
        var events = BuildEvents(name, map.Objects, map.Warps.Select(w => Warp(w, name)).ToList(), map.Triggers, map.Signs, context, owner);
        _warps[id] = [.. map.Warps.Select(w => (w.X, w.Y, MapIdOf(w.Destination), w.DestinationWarp))];

        // Connections
        // aislop-ignore-next-line ai-slop/csharp-linq-count -- a GroupBy group is a list, so Count() reads its stored count
        if (map.Connections.GroupBy(c => c.Direction).FirstOrDefault(g => g.Count() > 1 && g.Key <= ConnectionDirection.East) is { } twice)
            throw new InvalidOperationException($"{name} has {twice.Count()} {twice.Key} connections; a side has one.");
        var connections = map.Connections.Select(c => (c.Direction, c.Offset, MapIdOf(c.Map))).ToList();
        _connections[id] = connections;
        foreach (var c in connections) _changedConnections.Add((id, c.Direction));

        var layout = Struct("MapHeader");
        var row = new byte[layout.Size];
        var writer = context.Writer(layout, row)
            .SetPointer("mapLayout", layoutAddress).SetPointer("events", events)
            .SetPointer("mapScripts", BuildMapScripts(name, map.Scripts, map.Tables, owner))
            .SetPointer("connections", BuildConnections(connections, context, owner))
            .Set("music", Named(map.MusicName, "song")).Set("nightMusic", map.NightMusicName is { } night ? Named(night, "song") : Named(map.MusicName, "song"))
            .Set("mapLayoutId", layoutId)
            .Set("regionMapSectionId", map.SectionRef is { } section ? (section.Key is not null ? _registry.Resolve(ExpansionContent.MapSections, section) : section.Id ?? Named(section, "map section")) : Constant("MAPSEC_NONE"))
            .Set("weather", Named(map.WeatherName, "weather")).Set("mapType", Named(map.MapTypeName, "map type")).Set("floorNumber", map.FloorNumber)
            .Set("allowCycling", map.AllowCycling ? 1 : 0).Set("allowEscaping", map.AllowEscaping ? 1 : 0).Set("allowRunning", map.AllowRunning ? 1 : 0)
            .Set("showMapName", map.ShowMapName ? 1 : 0).Set("cave", map.IsCave ? 1 : 0)
            .Set("battleType", Named(map.BattleSceneName, "battle scene"));
        _ = writer;
        return Place(row, owner);
    }

    private (int X, int Y, int Elevation, uint Map, int Warp) Warp(MapWarp w, string owner)
    {
        if (w.DestinationWarp is < 0 or > 254) throw new InvalidOperationException($"{owner}: a warp leads to warp {w.DestinationWarp}; a warp ID is 0 to 254.");
        return (w.X, w.Y, w.Elevation, MapIdOf(w.Destination), w.DestinationWarp);
    }

    private uint BuildEvents(string name, IReadOnlyList<MapObject> objects, IReadOnlyList<(int X, int Y, int Elevation, uint Map, int Warp)> warps,
        IReadOnlyList<MapTrigger> triggers, IReadOnlyList<MapSign> signs, Context context, string owner, IReadOnlyList<byte[]>? baseObjects = null,
        IReadOnlyList<byte[]>? baseWarps = null, IReadOnlyList<byte[]>? baseCoords = null, IReadOnlyList<byte[]>? baseBgs = null)
    {
        var localIds = new HashSet<int>();
        var template = Struct("ObjectEventTemplate");
        foreach (var raw in baseObjects ?? []) localIds.Add(raw[template["localId"].Offset]);
        var objectRows = new List<byte[]>(baseObjects ?? []);
        foreach (var o in objects)
        {
            if (o.LocalId is < 1 or > 239) throw new InvalidOperationException($"{name}: object local ID {o.LocalId} is not 1 to 239.");
            if (!localIds.Add(o.LocalId)) throw new InvalidOperationException($"{name}: two objects have local ID {o.LocalId}.");
            if (o.RangeX is < 0 or > 15 || o.RangeY is < 0 or > 15) throw new InvalidOperationException($"{name}: object {o.LocalId} wanders {o.RangeX} x {o.RangeY}; a range is 0 to 15.");
            uint graphics = o.Graphics.Key is not null ? _registry.Resolve(ExpansionContent.ObjectEventGraphics, o.Graphics) : o.Graphics.Id ?? checked((uint)Named(o.Graphics, "object-event graphics"));
            var row = new byte[template.Size];
            var w = context.Writer(template, row).Set("localId", o.LocalId).Set("graphicsId", graphics).Set("kind", Constant("OBJ_KIND_NORMAL"))
                .Set("x", o.X).Set("y", o.Y).Set("elevation", o.Elevation).Set("movementType", Named(o.MovementType, "movement type"))
                .Set("movementRangeX", o.RangeX).Set("movementRangeY", o.RangeY).Set("trainerType", Named(o.TrainerType, "trainer type"))
                .Set("trainerRange_berryTreeId", o.SightOrBerryTree)
                .SetPointer("script", o.Script is { } s ? ScriptAddress(s, $"{name} object {o.LocalId}") : 0)
                .Set("flagId", o.HideFlag is { } flag ? Encoding.Flag(flag) : 0);
            _ = w;
            objectRows.Add(row);
        }

        var warpLayout = Struct("WarpEvent");
        var warpRows = new List<byte[]>(baseWarps ?? []);
        foreach (var (x, y, elevation, map, warp) in warps)
        {
            var row = new byte[warpLayout.Size];
            context.Writer(warpLayout, row).Set("x", x).Set("y", y).Set("elevation", elevation).Set("warpId", warp).Set("mapId", map);
            warpRows.Add(row);
        }

        var coordLayout = Struct("CoordEvent");
        var coordRows = new List<byte[]>(baseCoords ?? []);
        foreach (var t in triggers)
        {
            var row = new byte[coordLayout.Size];
            context.Writer(coordLayout, row).Set("x", t.X).Set("y", t.Y).Set("elevation", t.Elevation)
                .Set("trigger", Encoding.Var(t.Var)).Set("index", t.Value).SetPointer("script", ScriptAddress(t.Script, $"{name} trigger ({t.X}, {t.Y})"));
            coordRows.Add(row);
        }

        var bgLayout = Struct("BgEvent");
        var bgRows = new List<byte[]>(baseBgs ?? []);
        foreach (var s in signs)
        {
            var row = new byte[bgLayout.Size];
            context.Writer(bgLayout, row).Set("x", s.X).Set("y", s.Y).Set("elevation", s.Elevation).Set("kind", Named(s.Facing, "sign facing"));
            int union = bgLayout.TryGetField("bgUnion.script", out var script) ? script.Offset : bgLayout["bgUnion"].Offset;
            BinaryPrimitives.WriteUInt32LittleEndian(row.AsSpan(union), ScriptAddress(s.Script, $"{name} sign ({s.X}, {s.Y})"));
            bgRows.Add(row);
        }

        foreach (var (rows, what) in new[] { (objectRows, "objects"), (warpRows, "warps"), (coordRows, "triggers"), (bgRows, "signs") })
            if (rows.Count > 255) throw new InvalidOperationException($"{name} has {rows.Count} {what}; a map's count is a u8 (255).");

        uint Array(List<byte[]> rows) => rows.Count == 0 ? 0 : Place([.. rows.SelectMany(r => r)], owner);
        var eventsLayout = Struct("MapEvents");
        var events = new byte[eventsLayout.Size];
        context.Writer(eventsLayout, events)
            .Set("objectEventCount", objectRows.Count).Set("warpCount", warpRows.Count).Set("coordEventCount", coordRows.Count).Set("bgEventCount", bgRows.Count)
            .SetPointer("objectEvents", Array(objectRows)).SetPointer("warps", Array(warpRows))
            .SetPointer("coordEvents", Array(coordRows)).SetPointer("bgEvents", Array(bgRows));
        return Place(events, owner);
    }

    private static readonly (MapScriptType Type, string Name)[] ScriptTypes =
    [
        (MapScriptType.OnLoad, "MAP_SCRIPT_ON_LOAD"), (MapScriptType.OnFrame, "MAP_SCRIPT_ON_FRAME_TABLE"),
        (MapScriptType.OnTransition, "MAP_SCRIPT_ON_TRANSITION"), (MapScriptType.OnWarpInto, "MAP_SCRIPT_ON_WARP_INTO_MAP_TABLE"),
        (MapScriptType.OnResume, "MAP_SCRIPT_ON_RESUME"), (MapScriptType.OnDiveWarp, "MAP_SCRIPT_ON_DIVE_WARP"),
        (MapScriptType.OnReturnToField, "MAP_SCRIPT_ON_RETURN_TO_FIELD"),
    ];

    private byte TypeValue(MapScriptType type) => checked((byte)Named(ScriptTypes.Single(t => t.Type == type).Name, "map script type"));

    private uint BuildMapScripts(string name, IReadOnlyDictionary<MapScriptType, MapScript> scripts, IReadOnlyDictionary<MapScriptType, List<MapScriptEntry>> tables, string owner,
        IReadOnlyList<(byte Type, uint Pointer)>? baseEntries = null)
    {
        var entries = new List<(byte Type, uint Pointer)>();
        foreach (var (type, script) in scripts) entries.Add((TypeValue(type), ScriptAddress(script, $"{name} {type} script")));
        foreach (var (type, list) in tables)
        {
            var bytes = new List<byte>();
            foreach (var entry in list)
            {
                ushort var = Encoding.Var(entry.Var);
                if (entry.Value is < 0 or > ushort.MaxValue) throw new InvalidOperationException($"{name}: a {type} entry compares {entry.Var} with {entry.Value}; values are 0 to 65535.");
                bytes.AddRange(BitConverter.GetBytes(var));
                bytes.AddRange(BitConverter.GetBytes((ushort)entry.Value));
                bytes.AddRange(BitConverter.GetBytes(ScriptAddress(entry.Script, $"{name} {type} entry {entry.Var}")));
            }

            bytes.AddRange(new byte[2]);
            entries.Add((TypeValue(type), Place([.. bytes], owner, 2)));
        }

        foreach (var entry in baseEntries ?? [])
            if (!entries.Any(e => e.Type == entry.Type)) entries.Add(entry);
        if (entries.Count == 0) return 0;
        var table = new List<byte>();
        foreach (var (type, pointer) in entries.OrderBy(e => e.Type))
        {
            table.Add(type);
            table.AddRange(BitConverter.GetBytes(pointer));
        }

        table.Add(0);
        return Place([.. table], owner, 1);
    }

    private uint BuildConnections(IReadOnlyList<(ConnectionDirection Direction, int Offset, uint Map)> connections, Context context, string owner)
    {
        if (connections.Count == 0) return 0;
        var one = Struct("MapConnection");
        var bytes = new byte[one.Size * connections.Count];
        for (int i = 0; i < connections.Count; i++)
        {
            var row = new byte[one.Size];
            context.Writer(one, row).Set("direction", DirectionValue(connections[i].Direction)).Set("offset", connections[i].Offset).Set("mapId", connections[i].Map);
            row.CopyTo(bytes, i * one.Size);
        }

        var list = Struct("MapConnections");
        var header = new byte[list.Size];
        context.Writer(list, header).Set("count", connections.Count).SetPointer("connections", Place(bytes, owner));
        return Place(header, owner);
    }

    private long DirectionValue(ConnectionDirection direction) => Named("CONNECTION_" + direction.ToString().ToUpperInvariant(), "connection direction");

    private ConnectionDirection Direction(long value) => Enum.GetValues<ConnectionDirection>().First(d => DirectionValue(d) == value);

    // ---------------------------------------------------------------------------------------------------------------------------
    // Base maps

    internal uint BaseHeaderAddress(uint map) => Guest.Memory.Read32(Guest.Memory.Read32(_game.Symbols.Address("gMapGroups") + (map >> 8) * 4) + (map & 0xFF) * 4);

    private static List<byte[]> Rows(uint array, int count, int size) =>
        [.. Enumerable.Range(0, count).Select(i => Enumerable.Range(0, size).Select(b => Guest.Memory.Read8(array + (uint)(i * size + b))).ToArray())];

    private void ReadBaseMap(uint id, uint header)
    {
        var h = Struct("MapHeader");
        uint connections = Guest.Memory.Read32(header + (uint)h["connections"].Offset);
        var list = new List<(ConnectionDirection, int, uint)>();
        if (connections != 0)
        {
            var c = Struct("MapConnection");
            int count = (int)Guest.Memory.Read32(connections + (uint)Struct("MapConnections")["count"].Offset);
            uint array = Guest.Memory.Read32(connections + (uint)Struct("MapConnections")["connections"].Offset);
            foreach (var row in Rows(array, count, c.Size))
            {
                long direction = row[c["direction"].Offset];
                if (Enum.GetValues<ConnectionDirection>().Any(d => DirectionValue(d) == direction))
                    list.Add((Direction(direction), BinaryPrimitives.ReadInt32LittleEndian(row.AsSpan(c["offset"].Offset)), BinaryPrimitives.ReadUInt32LittleEndian(row.AsSpan(c["mapId"].Offset))));
            }
        }

        _connections[id] = list;
        uint events = Guest.Memory.Read32(header + (uint)h["events"].Offset);
        var e = Struct("MapEvents");
        var w = Struct("WarpEvent");
        var warps = new List<(int, int, uint, int)>();
        if (events != 0)
        {
            int count = Guest.Memory.Read8(events + (uint)e["warpCount"].Offset);
            foreach (var row in Rows(Guest.Memory.Read32(events + (uint)e["warps"].Offset), count, w.Size))
                warps.Add((BinaryPrimitives.ReadInt16LittleEndian(row.AsSpan(w["x"].Offset)), BinaryPrimitives.ReadInt16LittleEndian(row.AsSpan(w["y"].Offset)),
                    BinaryPrimitives.ReadUInt32LittleEndian(row.AsSpan(w["mapId"].Offset)), row[w["warpId"].Offset]));
        }

        _warps[id] = warps;
        uint layout = Guest.Memory.Read32(header + (uint)h["mapLayout"].Offset);
        if (layout != 0) _primaryTilesets[id] = Guest.Memory.Read32(layout + (uint)Struct("MapLayout")["primaryTileset"].Offset);
    }

    private HashSet<uint> ApplyPatches(CompositionReport report)
    {
        var patched = new HashSet<uint>();
        var order = report.Order.Select((m, i) => (m, i)).ToDictionary(p => p.m, p => p.i, StringComparer.Ordinal);
        var claims = new Dictionary<(uint Map, string Part), string>();
        // The player's order, highest first: the first mod to claim a part of a map keeps it; then the fixed composition order
        var byMap = _patches.Select(p => (p.Mod, p.Patch, Id: MapIdOf(p.Patch.Map)))
            .OrderBy(p => _registry.RankOf(p.Mod)).ThenBy(p => order.TryGetValue(p.Mod, out int i) ? i : int.MaxValue).ThenBy(p => p.Mod, StringComparer.Ordinal)
            .GroupBy(p => p.Id);
        var h = Struct("MapHeader");
        var e = Struct("MapEvents");
        foreach (var group in byMap)
        {
            uint id = group.Key;
            if (id >= Constant("FIRST_ADDED_MAP")) throw new InvalidOperationException($"{group.First().Mod} patches {NameOf(id)}, an added map; patches change base maps.");
            uint header = BaseHeaderAddress(id);
            string name = NameOf(id);
            ReadBaseMap(id, header);
            uint events = Guest.Memory.Read32(header + (uint)h["events"].Offset);
            int Count(string field) => events == 0 ? 0 : Guest.Memory.Read8(events + (uint)e[field].Offset);
            List<byte[]> Base(string pointer, string count, string structName) => events == 0 ? [] : Rows(Guest.Memory.Read32(events + (uint)e[pointer].Offset), Count(count), Struct(structName).Size);
            var objects = Base("objectEvents", "objectEventCount", "ObjectEventTemplate");
            var warps = Base("warps", "warpCount", "WarpEvent");
            var coords = Base("coordEvents", "coordEventCount", "CoordEvent");
            var bgs = Base("bgEvents", "bgEventCount", "BgEvent");
            var connections = _connections[id];
            var scripts = BaseScripts(Guest.Memory.Read32(header + (uint)h["mapScripts"].Offset));
            var template = Struct("ObjectEventTemplate");
            var warpLayout = Struct("WarpEvent");
            var newObjects = new List<MapObject>();
            var newWarps = new List<(int, int, int, uint, int)>();
            var triggers = new List<MapTrigger>();
            var signs = new List<MapSign>();
            var setScripts = new Dictionary<MapScriptType, MapScript>();
            var mods = new List<string>();

            bool Claim(string mod, string part)
            {
                if (claims.TryGetValue((id, part), out string? holder) && holder != mod)
                {
                    _conflicts.Add(new MapConflict(name, part, holder, mod));
                    return false;
                }

                claims[(id, part)] = mod;
                return true;
            }

            foreach (var (mod, patch, _) in group)
            {
                mods.Add(mod);
                string owner = $"{name} (patched by {mod})";
                foreach (int localId in patch.RemovedObjects.Where(l => Claim(mod, $"object {l}")))
                {
                    int before = objects.Count;
                    objects.RemoveAll(r => r[template["localId"].Offset] == localId);
                    if (objects.Count == before) throw new InvalidOperationException($"{owner} removes object {localId}, which the map does not have.");
                }

                newObjects.AddRange(patch.AddedObjects.Where(o => Claim(mod, $"object {o.LocalId}")));
                foreach (var (index, warp) in patch.ReplacedWarps)
                {
                    if (index < 0 || index >= warps.Count) throw new InvalidOperationException($"{owner} replaces warp {index}; the map has {warps.Count}.");
                    if (!Claim(mod, $"warp {index}")) continue;
                    var w = Warp(warp, owner);
                    var row = warps[index];
                    BinaryPrimitives.WriteUInt32LittleEndian(row.AsSpan(warpLayout["mapId"].Offset), w.Map);
                    row[warpLayout["warpId"].Offset] = checked((byte)w.Warp);
                }

                newWarps.AddRange(patch.AddedWarps.Select(w => Warp(w, owner)));
                triggers.AddRange(patch.AddedTriggers);
                signs.AddRange(patch.AddedSigns);
                foreach (var (direction, connection) in patch.ConnectionChanges.Where(c => Claim(mod, $"{c.Key} connection")))
                {
                    connections.RemoveAll(c => c.Direction == direction);
                    if (connection is not null) connections.Add((direction, connection.Offset, MapIdOf(connection.Map)));
                    _changedConnections.Add((id, direction));
                }

                foreach (var (type, script) in patch.Scripts.Where(s => Claim(mod, $"{s.Key} script"))) setScripts[type] = script;
            }

            var layout = Guest.Memory.Read32(header + (uint)h["mapLayout"].Offset);
            int width = LayoutWidth(layout), height = LayoutHeight(layout);
            foreach (var (x, y, what) in newObjects.Select(o => (o.X, o.Y, $"object {o.LocalId}")).Concat(newWarps.Select(w => (w.Item1, w.Item2, "a warp")))
                         .Concat(triggers.Select(t => (t.X, t.Y, "a trigger"))).Concat(signs.Select(s => (s.X, s.Y, "a sign"))))
                if (x < 0 || y < 0 || x >= width || y >= height) throw new InvalidOperationException($"{name}: {what} added by {string.Join(", ", mods)} at ({x}, {y}) is outside the {width} x {height} map.");

            var context = new Context(_registry, group.First().Mod);
            string ownerTag = Owner;
            uint newEvents = BuildEvents(name, newObjects, newWarps, triggers, signs, context, ownerTag, objects, warps, coords, bgs);
            WriteRom(header + (uint)h["events"].Offset, newEvents);
            WriteRom(header + (uint)h["connections"].Offset, BuildConnections(connections, context, ownerTag));
            if (setScripts.Count > 0) WriteRom(header + (uint)h["mapScripts"].Offset, BuildMapScripts(name, setScripts, new Dictionary<MapScriptType, List<MapScriptEntry>>(), ownerTag, scripts));
            _warps[id] = [.. warps.Select(r => ((int)BinaryPrimitives.ReadInt16LittleEndian(r.AsSpan(warpLayout["x"].Offset)), (int)BinaryPrimitives.ReadInt16LittleEndian(r.AsSpan(warpLayout["y"].Offset)),
                BinaryPrimitives.ReadUInt32LittleEndian(r.AsSpan(warpLayout["mapId"].Offset)), (int)r[warpLayout["warpId"].Offset])), .. newWarps.Select(w => (w.Item1, w.Item2, w.Item4, w.Item5))];
            patched.Add(id);
        }

        return patched;
    }

    private static List<(byte Type, uint Pointer)> BaseScripts(uint table)
    {
        var entries = new List<(byte, uint)>();
        if (table == 0) return entries;
        for (uint at = table; Guest.Memory.Read8(at) != 0; at += 5)
            entries.Add((Guest.Memory.Read8(at), (uint)(Guest.Memory.Read8(at + 1) | Guest.Memory.Read8(at + 2) << 8 | Guest.Memory.Read8(at + 3) << 16 | Guest.Memory.Read8(at + 4) << 24)));
        return entries;
    }

    private static void WriteRom(uint address, uint value)
    {
        // A base map header is the game's data: in the cartridge, or in an extended ROM's data past it
        if (!Guest.Memory.TryGetGameData(address, 4, out var header)) throw new InvalidOperationException($"A base map header at 0x{address:X8} is not the game's data.");
        BinaryPrimitives.WriteUInt32LittleEndian(header, value);
    }

    // ---------------------------------------------------------------------------------------------------------------------------
    // Checks

    private static ConnectionDirection Opposite(ConnectionDirection d) => d switch
    {
        ConnectionDirection.North => ConnectionDirection.South, ConnectionDirection.South => ConnectionDirection.North,
        ConnectionDirection.East => ConnectionDirection.West, ConnectionDirection.West => ConnectionDirection.East,
        ConnectionDirection.Dive => ConnectionDirection.Emerge, _ => ConnectionDirection.Dive,
    };

    private void CheckConnections()
    {
        // Every connection a mod made (an added map's, a patched side of a base map) and every one that leads to an added map must be
        // mirrored; the base game's own seams are as the game has them
        foreach (var (from, list) in _connections)
        {
            foreach (var (direction, offset, to) in list)
            {
                if (!_changedConnections.Contains((from, direction)) && !_keyOf.ContainsKey(to)) continue;
                if (!_connections.TryGetValue(to, out var back))
                    throw new InvalidOperationException($"{NameOf(from)} connects {direction} to {NameOf(to)}, which is no map.");
                bool mirrored = back.Any(b => b.Map == from && b.Direction == Opposite(direction) && (direction > ConnectionDirection.East || b.Offset == -offset));
                if (!mirrored)
                    throw new InvalidOperationException($"{NameOf(from)} connects {direction} to {NameOf(to)} at offset {offset}, and {NameOf(to)} has no {Opposite(direction)} connection back at offset {-offset}; "
                        + "a seam is walked from both sides, so give both maps the connection (patch a base map with GameMaps.Patch).");
                if (_primaryTilesets.TryGetValue(from, out uint a) && _primaryTilesets.TryGetValue(to, out uint b2) && a != b2 && direction <= ConnectionDirection.East)
                    _warnings.Add(new MapWarning(NameOf(from), $"its {direction} seam to {NameOf(to)} joins different primary tilesets; until the crossing the strip of {NameOf(to)} is drawn with {NameOf(from)}'s tilesets, so the seam rows must look right in both."));
            }
        }
    }

    private void CheckWarps()
    {
        foreach (uint from in _keyOf.Keys)
        {
            foreach (var (x, y, to, warp) in _warps[from])
            {
                if (!_warps.TryGetValue(to, out var targets)) throw new InvalidOperationException($"{NameOf(from)}'s warp at ({x}, {y}) leads to {NameOf(to)}, which is no map.");
                if (warp >= targets.Count)
                    throw new InvalidOperationException($"{NameOf(from)}'s warp at ({x}, {y}) leads to warp {warp} of {NameOf(to)}, which has {targets.Count} warps.");
            }
        }
    }

    /// <summary>Every warp, connection, heal location and Fly destination that still leads to <paramref name="map"/>.</summary>
    internal IEnumerable<MapReference> ReferencesTo(uint map, IReadOnlySet<uint> removed)
    {
        foreach (var (from, list) in _connections.Where(c => c.Key != map && !removed.Contains(c.Key)))
            foreach (var c in list.Where(c => c.Map == map)) yield return new MapReference(NameOf(from), "connection", c.Direction.ToString());
        foreach (var (from, list) in _warps.Where(w => w.Key != map && !removed.Contains(w.Key)))
            for (int i = 0; i < list.Count; i++)
                if (list[i].Map == map) yield return new MapReference(NameOf(from), "warp", i.ToString(System.Globalization.CultureInfo.InvariantCulture));
        foreach (var reference in TableReferences(map)) yield return reference;
    }

    private IEnumerable<MapReference> TableReferences(uint map)
    {
        // Heal locations, base (sHealLocations, when the build names it) and added, and added sections' Fly maps
        var heal = Struct("HealLocation");
        var healNames = _game.Ids.Tables.TryGetValue("healLocations", out var names) ? names : null;
        if (healNames is not null && _game.Symbols.TryGetAddress("sHealLocations", out uint baseHeal))
        {
            foreach (var (name, value) in healNames.Where(n => n.Value > 0))
                if (Guest.Memory.Read32(baseHeal + (uint)((value - 1) * heal.Size) + (uint)heal["mapId"].Offset) == map) yield return new MapReference(name, "heal location", value.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        foreach (var (kind, table, structName, field) in new[] { (ExpansionContent.HealLocations, "gADMG_AddedHealLocations", "ADMG_AddedHealLocation", "location.mapId"),
                     (ExpansionContent.HealLocations, "gADMG_AddedHealLocations", "ADMG_AddedHealLocation", "respawnMap"), (ExpansionContent.MapSections, "gADMG_AddedMapSections", "ADMG_AddedMapSection", "flyMap") })
        {
            if (_registry.Report is not { } report || !report.Added.TryGetValue(kind, out var rows) || !Guest.Machine.Relocations.Contains(table)) continue;
            var layout = Struct(structName);
            int offset = layout.TryGetField(field, out var f) ? f.Offset : layout["location"].Offset + Struct("HealLocation")["mapId"].Offset;
            foreach (var (key, id) in rows)
                if (Guest.Memory.Read32(Guest.Machine.Relocations.AddressOf(table) + (id - _registry.Kinds[kind].FirstAdded) * (uint)layout.Size + (uint)offset) == map)
                    yield return new MapReference(key.ToString(), kind == ExpansionContent.MapSections ? "fly destination" : "heal location", field);
        }
    }
}
