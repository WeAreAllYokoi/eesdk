using System.Globalization;
using EmeraldExpansion.Sdk.Content;
using ADMG101.ModApi.Content;
using ADMG101.ModApi.Resources;

namespace EmeraldExpansion.Sdk.Maps;

/// <summary>
/// One map of the running game, base or added, and the facts of its header and layout. Every property reads the game's own data now:
/// a base map's header in ROM (with any patches mods made), an added map's in native memory.
/// </summary>
public sealed class MapInfo
{
    private readonly ExpansionGame _game;

    internal MapInfo(ExpansionGame game, MapId id, string? name, ContentKey? key, uint header)
    {
        _game = game;
        Id = id;
        Name = name;
        Key = key;
        HeaderAddress = header;
    }

    /// <summary>The map's 32-bit identity: <c>group &lt;&lt; 8 | num</c> for a base map, <c>FIRST_ADDED_MAP</c> and up for an added one.</summary>
    public MapId Id { get; }

    /// <summary>A base map's <c>MAP_</c> name, or null for an added map.</summary>
    public string? Name { get; }

    /// <summary>An added map's key, <c>mod-id:name</c>, or null for a base map.</summary>
    public ContentKey? Key { get; }

    /// <summary>Whether a mod added the map.</summary>
    public bool IsAdded => Key is not null;

    /// <summary>The mod that added the map, or null for a base map.</summary>
    public string? Owner => Key?.ModId;

    /// <summary>Where the map's header (<c>struct MapHeader</c>) is.</summary>
    public uint HeaderAddress { get; }

    private uint Field(string structName, uint at, string field)
    {
        var access = _game.Layout.Access(structName, field);
        return access.ReadUInt(at);
    }

    /// <summary>The kind of map (<c>MAP_TYPE_</c>).</summary>
    public int MapType => (int)Field("MapHeader", HeaderAddress, "mapType");

    /// <summary><see cref="MapType"/>'s name.</summary>
    public string? MapTypeName => _game.Ids.MapTypes.NameOf(MapType);

    /// <summary>The map's music (<c>MUS_</c>).</summary>
    public int Music => (int)Field("MapHeader", HeaderAddress, "music");

    /// <summary>The map's weather (<c>WEATHER_</c>).</summary>
    public int Weather => (int)Field("MapHeader", HeaderAddress, "weather");

    /// <summary>The region map section (<c>MAPSEC_</c>, or <c>FIRST_ADDED_MAPSEC</c> and up for a section a mod added).</summary>
    public uint RegionMapSection => Field("MapHeader", HeaderAddress, "regionMapSectionId");

    /// <summary>The section's name as the game shows it, or null for a section without one.</summary>
    public string? RegionMapSectionName => GameMaps.SectionName(_game, RegionMapSection);

    /// <summary>The layout's ID (<c>LAYOUT_</c>, or <c>FIRST_ADDED_LAYOUT</c> and up).</summary>
    public uint LayoutId => Field("MapHeader", HeaderAddress, "mapLayoutId");

    /// <summary>Where the layout (<c>struct MapLayout</c>) is.</summary>
    public uint LayoutAddress => GameMaps.LayoutAddress(_game, LayoutId);

    /// <summary>The map's width in metatiles.</summary>
    public int Width => (int)Field("MapLayout", LayoutAddress, "width");

    /// <summary>The map's height in metatiles.</summary>
    public int Height => (int)Field("MapLayout", LayoutAddress, "height");

    /// <summary>Where the primary tileset is.</summary>
    public uint PrimaryTileset => Field("MapLayout", LayoutAddress, "primaryTileset");

    /// <summary>Where the secondary tileset is.</summary>
    public uint SecondaryTileset => Field("MapLayout", LayoutAddress, "secondaryTileset");

    /// <summary>Whether the layout uses FRLG's tileset split.</summary>
    public bool IsFrlg => Field("MapLayout", LayoutAddress, "isFrlg") != 0;

    /// <summary>Whether the player may ride a bike here.</summary>
    public bool AllowCycling => Field("MapHeader", HeaderAddress, "allowCycling") != 0;

    /// <summary>Whether Escape Rope and Dig work here.</summary>
    public bool AllowEscaping => Field("MapHeader", HeaderAddress, "allowEscaping") != 0;

    /// <summary>Whether the player may run here.</summary>
    public bool AllowRunning => Field("MapHeader", HeaderAddress, "allowRunning") != 0;

    /// <summary>Whether the game shows the map's name on entering it.</summary>
    public bool ShowMapName => Field("MapHeader", HeaderAddress, "showMapName") != 0;

    /// <summary>How many warp events the map has.</summary>
    public int WarpCount
    {
        get
        {
            uint events = Field("MapHeader", HeaderAddress, "events");
            return events == 0 ? 0 : (int)Field("MapEvents", events, "warpCount");
        }
    }

    /// <inheritdoc/>
    public override string ToString() => $"{Key?.ToString() ?? Name ?? Id.ToString()} (0x{Id.Value:X})";
}

/// <summary>Whether <see cref="GameMaps.Teleport"/> warped, and where to, or why not.</summary>
/// <param name="Accepted">Whether the game's warp started.</param>
/// <param name="Map">The map.</param>
/// <param name="X">The arrival x coordinate.</param>
/// <param name="Y">The arrival y coordinate.</param>
/// <param name="WarpId">The warp the player arrives on, or -1 for coordinates.</param>
/// <param name="Reason">Why it was refused, or null.</param>
public sealed record TeleportResult(bool Accepted, MapId Map, int X, int Y, int WarpId, string? Reason);

/// <summary>
/// The game's maps: every map, base and added, with its header and layout facts; teleporting through the game's own warp with
/// validated arrivals; and maps as mod content, declared while mods load: added maps with a C# builder or from Porymap's
/// <c>map.json</c>, patches to base maps, removed base maps, tilesets and object-event graphics, region map sections and heal
/// locations. The platform builds the game's structures from them as the game starts.
/// </summary>
public sealed class GameMaps
{
    private readonly ExpansionGame _game;

    internal GameMaps(ExpansionGame game) => _game = game;

    private IModContent Content => _game.Content;

    private MapComposer Composer => MapComposer.For(_game);

    private string ModId => _game.Mod.Manifest.Id;

    /// <summary>What composing the mods' maps did, once the game has started.</summary>
    public MapComposition? Composition => MapComposer.Composition;

    /// <summary>
    /// What composing every mod's maps did for the running game, as <see cref="Composition"/> but without a game of your own:
    /// for a host that reports the mods' clashes (<see cref="MapComposition.Conflicts"/>). Null before the game starts.
    /// </summary>
    public static MapComposition? LastComposition => MapComposer.Composition;

    // ------------------------------------------------------------------------------------------------------------------------------
    // Authoring

    /// <summary>
    /// Adds a map, keyed <c>your-mod-id:name</c>, with its own layout unless it shares one. Its <c>MapId</c> is given as the game starts
    /// (the same in every session of a save) and the map is then in <see cref="All"/>. Returns the key, for warps, connections and
    /// encounters (<see cref="GameTimeEncounters.Define"/> with <c>ContentRef.Added(key)</c>).
    /// </summary>
    /// <exception cref="NotSupportedException">The build has no maps as content.</exception>
    public ContentKey Add(string name, Action<MapBuilder> build)
    {
        ArgumentNullException.ThrowIfNull(build);
        var composer = Composer;
        var key = Content.Add(ExpansionContent.Maps, name);
        var map = new MapBuilder(key);
        build(map);
        if (map.SharedLayoutRef is null) Content.Add(ExpansionContent.Layouts, name);
        composer.AddMap(ModId, map);
        return key;
    }

    /// <summary>
    /// Changes a base map's events, connections or map scripts. Where another mod changes the same part, the mod higher in the
    /// player's list keeps its change, and the clash is reported.
    /// </summary>
    public void Patch(ContentRef baseMap, Action<MapPatch> patch)
    {
        ArgumentNullException.ThrowIfNull(patch);
        var builder = new MapPatch(baseMap);
        patch(builder);
        Composer.AddPatch(ModId, builder);
    }

    /// <summary>
    /// Removes a base map from the game as authored content: composition refuses it, naming each one, while any warp, connection, heal
    /// location or Fly destination still leads there (patch those first). A removed map leaves <see cref="All"/> and cannot be teleported
    /// to. Base scripts that warp to it are not scanned; they still reach its unchanged data.
    /// </summary>
    public void Remove(ContentRef baseMap) => Composer.AddRemoval(ModId, baseMap);

    /// <summary>Adds a tileset, keyed <c>your-mod-id:name</c>; maps of any mod draw with it by that key.</summary>
    public ContentKey AddTileset(string name, bool secondary, Action<TilesetBuilder> build)
    {
        ArgumentNullException.ThrowIfNull(build);
        var key = new ContentKey(ModId, name);
        key.Validate();
        var tileset = new TilesetBuilder(key, secondary);
        build(tileset);
        Composer.AddTileset(tileset);
        return key;
    }

    /// <summary>Adds object-event graphics, keyed <c>your-mod-id:name</c>; objects and scripts show them by that key.</summary>
    public ContentKey AddObjectGraphics(string name, Action<ObjectGraphicsBuilder> build)
    {
        ArgumentNullException.ThrowIfNull(build);
        var composer = Composer;
        var key = Content.Add(ExpansionContent.ObjectEventGraphics, name);
        var graphics = new ObjectGraphicsBuilder(key);
        build(graphics);
        composer.AddGraphics(ModId, graphics);
        return key;
    }

    /// <summary>Adds an object-event palette of 16 colours (a <c>gba-palette</c> resource or a PNG's palette); its ID is its palette tag.</summary>
    public ContentKey AddObjectPalette(string name, ModKey palette)
    {
        _ = Composer;
        ContentKey key = default;
        key = Content.Add(ExpansionContent.ObjectEventPalettes, name, row =>
        {
            byte[] colours = SdkHost.Mod.Resources.Resolve(palette, ADMG101.ModApi.Resources.GbaFormats.Palette).Bytes;
            if (colours.Length != 32) throw new InvalidOperationException($"Object palette {key}: {palette} has {colours.Length / 2} colours; an object palette has 16.");
            row.SetData("data", colours).Set("tag", ContentRef.Added(key), kind: ExpansionContent.ObjectEventPalettes);
        });
        return key;
    }

    /// <summary>Adds an object-event palette of 16 15-bit BGR colours.</summary>
    public ContentKey AddObjectPalette(string name, ushort[] colours)
    {
        ArgumentNullException.ThrowIfNull(colours);
        if (colours.Length != 16) throw new ArgumentException($"An object palette has 16 colours, not {colours.Length}.", nameof(colours));
        _ = Composer;
        byte[] bytes = [.. colours.SelectMany(c => new[] { (byte)c, (byte)(c >> 8) })];
        ContentKey key = default;
        key = Content.Add(ExpansionContent.ObjectEventPalettes, name, row => row.SetData("data", bytes).Set("tag", ContentRef.Added(key), kind: ExpansionContent.ObjectEventPalettes));
        return key;
    }

    /// <summary>
    /// Adds a region map section (a location): its name, the region and region map image it is on and its place there (or none), its
    /// popup theme, and its Fly data. Maps belong to it through <see cref="MapBuilder.Section"/>.
    /// </summary>
    public ContentKey AddSection(string name, MapSectionDefinition section)
    {
        ArgumentNullException.ThrowIfNull(section);
        _ = Composer;
        var encoding = Scripts.ScriptRegistry.Current?.Encoding ?? Scripts.ScriptEncoding.For(_game.Layout);
        var descriptor = _game.Layout.Descriptor;
        long Named(string n, string what) => descriptor.TryGetNamedValue(n, out long v) ? v : throw new KeyNotFoundException($"The build has no {what} named {n}.");
        return Content.Add(ExpansionContent.MapSections, name, row =>
        {
            row.Member("location", l => l.Set("x", section.X).Set("y", section.Y).Set("width", section.Width).Set("height", section.Height).SetText("name", section.Name))
                .Set("region", Named(section.Region, "region")).Set("regionMapType", Named(section.RegionMap, "region map")).Set("popupTheme", section.PopupTheme)
                .Set("visitedFlag", section.VisitedFlag is { } flag ? encoding.Flag(flag) : 0);
            if (section.FlyHealLocation is { } heal) row.Set("healLocation", heal, kind: ExpansionContent.HealLocations);
            else row.Set("healLocation", Named("HEAL_LOCATION_NONE", "heal location"));
            if (section.FlyMap is { } fly) row.Set("flyMap", fly, kind: ExpansionContent.Maps);
            else row.Set("flyMap", Named("MAP_UNDEFINED", "map"));
        });
    }

    /// <summary>
    /// Adds a heal location: where Fly lands (with a section whose <see cref="MapSectionDefinition.FlyHealLocation"/> names it), where
    /// <c>setrespawn</c> and a white-out return, and the healer the player then stands before.
    /// </summary>
    public ContentKey AddHealLocation(string name, HealLocationDefinition heal)
    {
        ArgumentNullException.ThrowIfNull(heal);
        _ = Composer;
        return Content.Add(ExpansionContent.HealLocations, name, row =>
        {
            row.Member("location", l => l.Set("mapId", heal.Map, kind: ExpansionContent.Maps).Set("x", heal.X).Set("y", heal.Y))
                .Set("respawnMap", heal.RespawnMap ?? heal.Map, kind: ExpansionContent.Maps).Set("respawnNpcLocalId", heal.HealerLocalId)
                .Set("respawnX", heal.RespawnX ?? heal.X).Set("respawnY", heal.RespawnY ?? heal.Y);
        });
    }

    /// <summary>
    /// Adds a map from Porymap's files (the decomp's own <c>map.json</c> and its <c>layouts.json</c> entry with the border and block
    /// data files), registered exactly like a builder map. See <see cref="PorymapImport"/>.
    /// </summary>
    public ContentKey Import(PorymapImport import, Action<MapBuilder>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(import);
        var plan = import.Read(_game, ModId);
        return Add(plan.Name, map =>
        {
            plan.Apply(map);
            configure?.Invoke(map);
        });
    }

    // ------------------------------------------------------------------------------------------------------------------------------
    // Enumeration and metadata

    /// <summary>Every map of the running game, base then added, in ID order; removed base maps are not listed.</summary>
    public IReadOnlyList<MapInfo> All
    {
        get
        {
            var list = new List<MapInfo>();
            uint undefined = Constant("MAP_UNDEFINED"), groups = Constant("MAP_GROUPS_COUNT");
            var removed = Composition?.Removed ?? new HashSet<uint>();
            foreach (var (name, id) in _game.Ids.Maps.OrderBy(m => m.Value.Value))
            {
                if (id.Value == undefined || id.Value >> 8 >= groups || removed.Contains(id.Value) || list.Count > 0 && list[^1].Id == id) continue;
                list.Add(new MapInfo(_game, id, name, null, BaseHeader(id.Value)));
            }

            if (Composition is { } composition)
                foreach (var (key, id) in composition.Maps.OrderBy(m => m.Value.Value))
                    list.Add(new MapInfo(_game, id, null, key, composition.Headers[id.Value]));
            return list;
        }
    }

    /// <summary>A map by ID.</summary>
    /// <exception cref="KeyNotFoundException">No map has this ID (or it was removed).</exception>
    public MapInfo this[MapId id] => TryGet(id, out var map) ? map : throw new KeyNotFoundException($"No map has ID 0x{id.Value:X}.");

    /// <summary>A map by ID, if there is one.</summary>
    public bool TryGet(MapId id, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out MapInfo? map)
    {
        map = null;
        if (Composition is { } c && c.Removed.Contains(id.Value)) return false;
        if (id.Value >= Constant("FIRST_ADDED_MAP"))
        {
            if (Composition is not { } composition || !composition.Headers.TryGetValue(id.Value, out uint header)) return false;
            map = new MapInfo(_game, id, null, composition.Maps.First(m => m.Value == id).Key, header);
            return true;
        }

        if (_game.Ids.Maps.NameOf(id) is not { } name || id.Value == Constant("MAP_UNDEFINED")) return false;
        map = new MapInfo(_game, id, name, null, BaseHeader(id.Value));
        return true;
    }

    /// <summary>A map by its <c>MAP_</c> name or its key (<c>mod-id:name</c>), if there is one.</summary>
    public bool TryFind(string nameOrKey, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out MapInfo? map)
    {
        map = null;
        if (nameOrKey.Contains(':', StringComparison.Ordinal))
            return Composition?.Maps.TryGetValue(ContentKey.Parse(nameOrKey), out var added) == true && TryGet(added, out map);
        return _game.Ids.Maps.TryGetValue(nameOrKey, out var id) && TryGet(id, out map);
    }

    /// <summary>The map the player is on.</summary>
    public MapInfo Current => this[_game.Location.Map];

    /// <summary>Every warp, connection, heal location and Fly destination that leads to a map, once the game has started.</summary>
    public IReadOnlyList<MapReference> ReferencesTo(MapId map)
    {
        if (MapComposer.Current is not { Result: not null } composer)
            throw new InvalidOperationException("References are known once the maps are composed, as the game starts.");
        return [.. composer.ReferencesTo(map.Value, composer.Result.Removed)];
    }

    private uint Constant(string name) => checked((uint)_game.Layout.Descriptor.Constant(name));

    private uint BaseHeader(uint map) =>
        Guest.Memory.Read32(Guest.Memory.Read32(_game.Symbols.Address("gMapGroups") + (map >> 8) * 4) + (map & 0xFF) * 4);

    internal static uint LayoutAddress(ExpansionGame game, uint layoutId)
    {
        uint first = checked((uint)game.Layout.Descriptor.Constant("FIRST_ADDED_LAYOUT"));
        if (layoutId < first) return Guest.Memory.Read32(game.Symbols.Address("gMapLayouts") + (layoutId - 1) * 4);
        uint table = Guest.Machine.Relocations.Contains("gADMG_AddedLayouts") ? Guest.Machine.Relocations.AddressOf("gADMG_AddedLayouts") : game.Symbols.Address("gADMG_AddedLayouts");
        return Guest.Memory.Read32(table + (layoutId - first) * 4);
    }

    internal static string? SectionName(ExpansionGame game, uint section)
    {
        var descriptor = game.Layout.Descriptor;
        uint name;
        if (section >= descriptor.Constant("FIRST_ADDED_MAPSEC"))
        {
            var row = descriptor.Struct("ADMG_AddedMapSection");
            uint first = checked((uint)descriptor.Constant("FIRST_ADDED_MAPSEC"));
            if (!Guest.Machine.Relocations.Contains("gADMG_AddedMapSections") || SdkHost.Registry?.Report?.Counts.GetValueOrDefault(ExpansionContent.MapSections) is not { } count || section - first >= count) return null;
            uint at = Guest.Machine.Relocations.AddressOf("gADMG_AddedMapSections") + (section - first) * (uint)row.Size + (uint)row["location"].Offset;
            name = Guest.Memory.Read32(at + (uint)descriptor.Struct("RegionMapLocation")["name"].Offset);
        }
        else if (section < descriptor.Constant("MAPSEC_NONE"))
        {
            var location = descriptor.Struct("RegionMapLocation");
            name = Guest.Memory.Read32(game.Symbols.Address("gRegionMapEntries") + section * (uint)location.Size + (uint)location["name"].Offset);
        }
        else
        {
            return null;
        }

        if (name == 0) return null;
        var bytes = new List<byte>();
        for (uint at = name; bytes.Count < 64; at++)
        {
            byte b = Guest.Memory.Read8(at);
            if (b == 0xFF) break;
            bytes.Add(b);
        }

        return game.Layout.StateLayout?.Text?.Decode([.. bytes]) ?? Convert.ToHexString([.. bytes]);
    }

    // ------------------------------------------------------------------------------------------------------------------------------
    // Teleport

    /// <summary>
    /// Where <paramref name="arrival"/> puts the player on <paramref name="map"/>, or why it cannot: outside the map, past the warp
    /// setter's coordinate range (the game's <c>SetWarpDestination</c> takes signed bytes, 0 to 127), an impassable block, or water
    /// while not surfing. Water is the game's own <c>MetatileBehavior_IsSurfableWaterOrUnderwater</c>, so the check needs the game
    /// thread's <paramref name="context"/>; without one, water is not checked.
    /// </summary>
    public TeleportResult Check(MapId map, MapArrival? arrival = null, bool? surfing = null, GuestContext? context = null)
    {
        if (!TryGet(map, out var info)) return new TeleportResult(false, map, -1, -1, -1, $"no map has ID 0x{map.Value:X}");
        arrival ??= MapArrival.Default;
        int warpId = -1;
        int x, y;
        switch (arrival)
        {
            case MapArrival.Coordinates c:
                (x, y) = (c.X, c.Y);
                break;
            case MapArrival.WarpEvent w:
                if (w.WarpId < 0 || w.WarpId >= info.WarpCount) return new TeleportResult(false, map, -1, -1, w.WarpId, $"{info} has {info.WarpCount} warps, not warp {w.WarpId}");
                (x, y) = WarpCoordinates(info, w.WarpId);
                warpId = w.WarpId;
                break;
            default:
                if (Composition?.Arrivals.TryGetValue(map.Value, out var a) == true) (x, y) = a;
                else if (info.WarpCount > 0) { (x, y) = WarpCoordinates(info, 0); warpId = 0; }
                else (x, y) = (info.Width / 2, info.Height / 2);
                break;
        }

        string? reason = ArrivalProblem(info, x, y, surfing ?? IsSurfing(), context);
        return new TeleportResult(reason is null, map, x, y, warpId, reason);
    }

    /// <summary>
    /// Warps the player to <paramref name="map"/> through the game's own warp (<c>SetWarpDestination</c>, <c>DoWarp</c>): music,
    /// fades, weather and the map's scripts behave as for any warp, whether or not the maps are adjacent. Call it at an idle field
    /// boundary (<see cref="ExpansionGame.RunAtFieldBoundary"/>); <see cref="TeleportAtFieldBoundary"/> does that. Returns the checked
    /// arrival, refused with the reason if it is not valid.
    /// </summary>
    public TeleportResult Teleport(GuestContext context, MapId map, MapArrival? arrival = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!_game.IsFieldIdle(context)) return new TeleportResult(false, map, -1, -1, -1, "the field is not idle (a script, menu, battle or warp is running)");
        var result = Check(map, arrival, context: context);
        if (!result.Accepted) return result;
        bool onWarp = result.WarpId >= 0 && arrival is not MapArrival.Coordinates;
        _game.Functions.Call(context, "SetWarpDestination", map.Value, onWarp ? (uint)result.WarpId : 0xFFFFFFFF,
            onWarp ? 0xFFFFFFFF : (uint)result.X, onWarp ? 0xFFFFFFFF : (uint)result.Y);
        _game.Functions.Call(context, "DoWarp");
        _game.Functions.Call(context, "ResetInitialPlayerAvatarState");
        return result;
    }

    /// <summary><see cref="Teleport"/> at the next idle field boundary; <paramref name="done"/> gets the result.</summary>
    public void TeleportAtFieldBoundary(MapId map, MapArrival? arrival = null, Action<TeleportResult>? done = null) =>
        _game.RunAtFieldBoundary(context => done?.Invoke(Teleport(context, map, arrival)));

    private (int X, int Y) WarpCoordinates(MapInfo info, int warp)
    {
        uint events = _game.Layout.Access("MapHeader", "events").ReadUInt(info.HeaderAddress);
        uint warps = _game.Layout.Access("MapEvents", "warps").ReadUInt(events);
        uint at = warps + (uint)(warp * _game.Layout.Struct("WarpEvent").Size);
        return ((short)_game.Layout.Access("WarpEvent", "x").ReadUInt(at), (short)_game.Layout.Access("WarpEvent", "y").ReadUInt(at));
    }

    private bool IsSurfing()
    {
        uint flags = _game.Layout.Access("PlayerAvatar", "flags").ReadUInt(_game.Symbols.Address("gPlayerAvatar"));
        return (flags & Constant("PLAYER_AVATAR_FLAG_SURFING")) != 0;
    }

    private string? ArrivalProblem(MapInfo info, int x, int y, bool surfing, GuestContext? context)
    {
        int width = info.Width, height = info.Height;
        if (x < 0 || y < 0 || x >= width || y >= height) return $"({x}, {y}) is outside {info}, which is {width} x {height}";
        if (x > sbyte.MaxValue || y > sbyte.MaxValue) return $"({x}, {y}) is past the game's warp setter, which takes coordinates up to 127";
        var descriptor = _game.Layout.Descriptor;
        uint map = _game.Layout.Access("MapLayout", "map").ReadUInt(info.LayoutAddress);
        ushort block = Guest.Memory.Read16(map + (uint)((y * width + x) * 2));
        uint collision = (block & Constant("MAPGRID_COLLISION_MASK")) >> (int)Constant("MAPGRID_COLLISION_SHIFT");
        uint elevation = (block & Constant("MAPGRID_ELEVATION_MASK")) >> (int)Constant("MAPGRID_ELEVATION_SHIFT");
        int metatile = block & (int)Constant("MAPGRID_METATILE_ID_MASK");
        if (collision != 0) return $"({x}, {y}) of {info} is impassable (collision {collision}, metatile {metatile})";
        int primary = (int)Constant(info.IsFrlg ? "NUM_METATILES_IN_PRIMARY_FRLG" : "NUM_METATILES_IN_PRIMARY");
        uint tileset = metatile < primary ? info.PrimaryTileset : info.SecondaryTileset;
        uint attributes = _game.Layout.Access("Tileset", "metatileAttributes").ReadUInt(tileset);
        int index = metatile < primary ? metatile : metatile - primary;
        uint behavior = info.IsFrlg ? Guest.Memory.Read32(attributes + (uint)index * 4) & Constant("METATILE_ATTR_BEHAVIOR_MASK_FRLG")
            : Guest.Memory.Read16(attributes + (uint)index * 2) & Constant("METATILE_ATTR_BEHAVIOR_MASK");
        if (!surfing && context is not null && _game.Functions.Call(context, "MetatileBehavior_IsSurfableWaterOrUnderwater", behavior).Value != 0)
            return $"({x}, {y}) of {info} is water (behavior {behavior}) and the player is not surfing";
        _ = elevation;
        _ = descriptor;
        return null;
    }
}

/// <summary>A region map section a mod adds (<see cref="GameMaps.AddSection"/>).</summary>
public sealed record MapSectionDefinition
{
    /// <summary>The name the popup, the summary screen and the region map show.</summary>
    public required string Name { get; init; }

    /// <summary>The region (<c>REGION_</c>).</summary>
    public string Region { get; init; } = "REGION_HOENN";

    /// <summary>The region map image it is drawn on (<c>REGION_MAP_</c>).</summary>
    public string RegionMap { get; init; } = "REGION_MAP_HOENN";

    /// <summary>Its cell on that image (x).</summary>
    public int X { get; init; }

    /// <summary>Its cell on that image (y).</summary>
    public int Y { get; init; }

    /// <summary>How many cells wide it is; 0 for not on the region map (it can still be a Fly destination for scripts).</summary>
    public int Width { get; init; }

    /// <summary>How many cells high it is.</summary>
    public int Height { get; init; }

    /// <summary>The map name popup's theme (<c>MAPPOPUP_THEME_</c>, 0 for wood).</summary>
    public int PopupTheme { get; init; }

    /// <summary>A Fly destination once this flag is set (<c>FLAG_</c>), or null for none.</summary>
    public string? VisitedFlag { get; init; }

    /// <summary>Where Fly lands: a heal location (base or added), or null to use <see cref="FlyMap"/>'s default arrival.</summary>
    public ContentRef? FlyHealLocation { get; init; }

    /// <summary>The map Fly lands on when no heal location is given.</summary>
    public ContentRef? FlyMap { get; init; }
}

/// <summary>A heal location a mod adds (<see cref="GameMaps.AddHealLocation"/>).</summary>
public sealed record HealLocationDefinition
{
    /// <summary>The map Fly and white-outs arrive on.</summary>
    public required ContentRef Map { get; init; }

    /// <summary>The arrival x coordinate.</summary>
    public required int X { get; init; }

    /// <summary>The arrival y coordinate.</summary>
    public required int Y { get; init; }

    /// <summary>Where a white-out returns, if not <see cref="Map"/> (the healer's map).</summary>
    public ContentRef? RespawnMap { get; init; }

    /// <summary>The healer's local ID on the respawn map, or 0 (<c>LOCALID_NONE</c>) for no healer.</summary>
    public int HealerLocalId { get; init; }

    /// <summary>Where the player stands after a white-out, if not (<see cref="X"/>, <see cref="Y"/>).</summary>
    public int? RespawnX { get; init; }

    /// <summary>Where the player stands after a white-out.</summary>
    public int? RespawnY { get; init; }
}
